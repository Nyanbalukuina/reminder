using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using System.Xml.Serialization;
using Microsoft.Win32;
using Reminder.UI;

public sealed class Appointment
{
    public const int AllDays = 127;
    public string Id { get; set; }
    public string Title { get; set; }
    public DateTime At { get; set; }
    public bool Notify { get; set; }
    public int Minutes { get; set; }
    public bool Notified { get; set; }
    public int RepeatDays { get; set; }
    public DateTime? LastNotifiedAt { get; set; }

    public bool IsDue(DateTime now)
    {
        return DueStart(now).HasValue;
    }

    public DateTime? DueStart(DateTime now)
    {
        if (!Notify) return null;
        DateTime earliest = now.AddMinutes(-2);
        DateTime latest = now.AddMinutes(Minutes);
        if (RepeatDays == 0)
            return !Notified && earliest <= At && At <= latest ? (DateTime?)At : null;

        for (int offset = 0; offset <= 7; offset++)
        {
            DateTime start = latest.Date.AddDays(-offset).Add(At.TimeOfDay);
            if (start < earliest || (LastNotifiedAt.HasValue && start <= LastNotifiedAt.Value)) return null;
            if (start <= latest && RunsOn(start.DayOfWeek)) return start;
        }
        return null;
    }

    public DateTime NextStart(DateTime now)
    {
        if (RepeatDays == 0) return At;
        for (int offset = 0; offset <= 7; offset++)
        {
            DateTime start = now.Date.AddDays(offset).Add(At.TimeOfDay);
            if (start >= now && RunsOn(start.DayOfWeek)) return start;
        }
        return At;
    }

    internal bool RunsOn(DayOfWeek day)
    {
        return (RepeatDays & (1 << (int)day)) != 0;
    }

}

internal sealed class AppointmentStore
{
    private static readonly XmlSerializer Serializer = new XmlSerializer(typeof(List<Appointment>));
    private readonly string path;

    public AppointmentStore(string path) { this.path = path; }

    public List<Appointment> Load()
    {
        if (!File.Exists(path)) return new List<Appointment>();
        using (var stream = File.OpenRead(path))
            return (List<Appointment>)Serializer.Deserialize(stream);
    }

    public void Save(List<Appointment> items)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temporary = path + ".tmp";
        using (var stream = new FileStream(temporary, FileMode.Create))
            Serializer.Serialize(stream, items);
        if (File.Exists(path)) File.Replace(temporary, path, null);
        else File.Move(temporary, path);
    }
}

internal static class ReminderClock
{
    public const int StepMinutes = 5;

    public static DateTime NextCheckAfter(DateTime now)
    {
        const long stepTicks = StepMinutes * TimeSpan.TicksPerMinute;
        return now.AddTicks(stepTicks - now.TimeOfDay.Ticks % stepTicks);
    }
}

internal sealed class UserSettings
{
    internal const string StartupArgument = "--startup";
    // Keep using the storage and startup entries created by earlier releases.
    private const string StartupName = "Reminder-4a15c466";
    private readonly string folder;
    private readonly string runKey;
    private readonly string executable;

    public UserSettings(string folder, string executable, string runKey = @"Software\Microsoft\Windows\CurrentVersion\Run")
    {
        this.folder = folder;
        this.executable = executable;
        this.runKey = runKey;
    }

    public static string DefaultFolder
    {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Reminder"); }
    }

    private string LanguagePath { get { return Path.Combine(folder, "language"); } }

    public string LanguageCode
    {
        get
        {
            try { return File.Exists(LanguagePath) ? File.ReadAllText(LanguagePath).Trim() : null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (System.Security.SecurityException) { return null; }
        }
    }

    public void SetLanguage(string code)
    {
        Directory.CreateDirectory(folder);
        string draft = LanguagePath + ".tmp";
        File.WriteAllText(draft, code);
        if (File.Exists(LanguagePath)) File.Replace(draft, LanguagePath, null);
        else File.Move(draft, LanguagePath);
    }

    public bool StartsAtSignIn
    {
        get
        {
            using (var key = Registry.CurrentUser.OpenSubKey(runKey))
                return key != null && key.GetValue(StartupName) is string;
        }
    }

    public void SetStartAtSignIn(bool enabled)
    {
        if (enabled)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(runKey))
                key.SetValue(StartupName, "\"" + executable + "\" " + StartupArgument, RegistryValueKind.String);
        }
        else
        {
            using (var key = Registry.CurrentUser.OpenSubKey(runKey, true))
                if (key != null) key.DeleteValue(StartupName, false);
        }
    }
}

internal static class App
{
    internal const string DisplayName = "Reminder";

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "--self-test") return SelfTest();
        bool startInTray = args.Contains(UserSettings.StartupArgument);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        string folder = UserSettings.DefaultFolder;
        var settings = new UserSettings(folder, Application.ExecutablePath);
        var text = new UiText(settings.LanguageCode);
        using (var instance = new Mutex(false, @"Local\Reminder-4a15c466"))
        {
            if (!instance.WaitOne(0))
            {
                if (!startInTray)
                    MessageBox.Show(text[TextKey.AlreadyRunning], DisplayName);
                return 0;
            }
            try
            {
                using (var iconStream = typeof(App).Assembly.GetManifestResourceStream("Reminder.ico"))
                using (var icon = new Icon(iconStream))
                using (var trayIcon = new Icon(icon, SystemInformation.SmallIconSize))
                using (var window = new ReminderWindow(new AppointmentStore(Path.Combine(folder, "appointments.xml")), settings, icon, trayIcon))
                {
                    if (startInTray)
                    {
                        using (var context = new ApplicationContext())
                        {
                            window.StartInTray(context);
                            Application.Run(context);
                        }
                    }
                    else Application.Run(window);
                }
                return 0;
            }
            catch (Exception error)
            {
                MessageBox.Show(text.Format(TextKey.StartupError, error.Message), DisplayName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
            finally { instance.ReleaseMutex(); }
        }
    }

    private static int SelfTest()
    {
        string folder = Path.Combine(Path.GetTempPath(), "ReminderTest-" + Guid.NewGuid().ToString("N"));
        try
        {
            DateTime at = new DateTime(2026, 12, 4, 13, 30, 0);
            var meeting = new Appointment { Id = "1", Title = "定例会議", At = at, Notify = true, Minutes = 10 };
            var store = new AppointmentStore(Path.Combine(folder, "appointments.xml"));
            var japanese = new UiText("ja");
            if (store.Load().Count != 0 || meeting.IsDue(at.AddMinutes(-11)) || !meeting.IsDue(at.AddMinutes(-10))
                || !meeting.IsDue(at) || meeting.IsDue(at.AddMinutes(3))
                || japanese.ReminderMessage(meeting.Title, at, at.AddMinutes(-10)) != "定例会議 - 10分前"
                || japanese.ReminderMessage(meeting.Title, at, at.AddMinutes(-7)) != "定例会議 - 7分前"
                || japanese.ReminderMessage(meeting.Title, at, at) != "定例会議 - 開始時刻") return 10;
            store.Save(new List<Appointment> { meeting });
            var loaded = store.Load().Single();
            if (loaded.Title != meeting.Title || loaded.At != at || !loaded.IsDue(at.AddMinutes(-5))) return 11;
            loaded.Notified = true;
            store.Save(new List<Appointment> { loaded });
            if (store.Load().Single().IsDue(at)) return 12;
            loaded.Notified = false;
            loaded.Notify = false;
            if (loaded.IsDue(at)) return 13;
            loaded.Notify = true;
            loaded.Minutes = 0;
            if (loaded.IsDue(at.AddSeconds(-1)) || !loaded.IsDue(at)) return 14;
            DateTime monday = new DateTime(2026, 12, 7, 14, 0, 0);
            var recurring = new Appointment { At = monday, Title = "定期会議", Notify = true, Minutes = 10, RepeatDays = 2 | 16 };
            if (recurring.IsDue(monday.AddMinutes(-11)) || recurring.DueStart(monday.AddMinutes(-10)) != monday
                || recurring.IsDue(monday.AddDays(1))
                || recurring.NextStart(monday.AddMinutes(1)) != monday.AddDays(3)) return 15;
            recurring.LastNotifiedAt = monday;
            store.Save(new List<Appointment> { recurring });
            recurring = store.Load().Single();
            if (recurring.IsDue(monday) || recurring.DueStart(monday.AddDays(3).AddMinutes(-5)) != monday.AddDays(3)
                || recurring.DueStart(monday.AddDays(7).AddMinutes(-5)) != monday.AddDays(7)) return 16;
            recurring.RepeatDays = Appointment.AllDays;
            recurring.At = monday.Date.AddMinutes(5);
            recurring.LastNotifiedAt = null;
            if (recurring.DueStart(recurring.At.AddMinutes(-10)) != recurring.At
                || recurring.NextStart(recurring.At.AddSeconds(1)) != recurring.At.AddDays(1)) return 17;
            recurring.Notify = false;
            if (recurring.IsDue(recurring.At.AddMinutes(-10))) return 18;
            DateTime beforeMeeting = at.AddMinutes(-10);
            if (ReminderClock.NextCheckAfter(beforeMeeting.AddMinutes(-3)) != beforeMeeting
                || ReminderClock.NextCheckAfter(beforeMeeting.AddMilliseconds(-100)) != beforeMeeting
                || ReminderClock.NextCheckAfter(beforeMeeting) != beforeMeeting.AddMinutes(5)
                || ReminderClock.NextCheckAfter(at.Date.AddHours(23).AddMinutes(58)) != at.Date.AddDays(1)) return 19;
            meeting.Notified = false;
            if (meeting.DueStart(ReminderClock.NextCheckAfter(beforeMeeting.AddMinutes(-3))) != at) return 20;
            var settings = new UserSettings(folder, Application.ExecutablePath);
            if (new UiText(settings.LanguageCode)[TextKey.Language] != "Language") return 21;
            settings.SetLanguage("zh-CN");
            if (new UiText(settings.LanguageCode)[TextKey.Language] != "语言") return 22;
            settings.SetLanguage("ko");
            if (new UiText(settings.LanguageCode)[TextKey.Language] != "언어") return 23;
            return 0;
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }
}
