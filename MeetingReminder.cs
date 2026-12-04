using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using System.Xml.Serialization;
using Microsoft.Win32;
using CheckBoxState = System.Windows.Forms.VisualStyles.CheckBoxState;

public sealed class Appointment
{
    public const int AllDays = 127;
    public const string DayNames = "日月火水木金土";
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

    private bool RunsOn(DayOfWeek day)
    {
        return (RepeatDays & (1 << (int)day)) != 0;
    }

    public string ScheduleLabel()
    {
        if (RepeatDays == 0)
            return At.ToString("yyyy/MM/dd", System.Globalization.CultureInfo.InvariantCulture);
        if (RepeatDays == AllDays) return "毎日";
        return string.Join("/", Enumerable.Range(0, 7)
            .Where(day => RunsOn((DayOfWeek)day)).Select(day => DayNames[day].ToString()));
    }

    public string Message(DateTime now)
    {
        return Message(now, At);
    }

    public string Message(DateTime now, DateTime start)
    {
        int remaining = (int)Math.Ceiling((start - now).TotalMinutes);
        return Title + (remaining > 0 ? " - " + remaining + "分前です" : " - 開始時刻です");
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
    private const string StartupName = "MeetingReminder-4a15c466";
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
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MeetingReminder"); }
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

internal sealed class AppPalette
{
    public static readonly AppPalette Business = new AppPalette(
        0xEAEFF3, 0xF6F8FA, 0xFFFFFF, 0x202B36, 0x4C5C69, 0x31475C, 0xFFFFFF, 0xA3AFBA, 0xDDE5EC);

    public readonly Color Window, Surface, Field, Text, Muted, Accent, OnAccent, Border, Header;

    private AppPalette(int window, int surface, int field, int text, int muted, int accent, int onAccent, int border, int header)
    {
        Window = Rgb(window);
        Surface = Rgb(surface);
        Field = Rgb(field);
        Text = Rgb(text);
        Muted = Rgb(muted);
        Accent = Rgb(accent);
        OnAccent = Rgb(onAccent);
        Border = Rgb(border);
        Header = Rgb(header);
    }

    private static Color Rgb(int rgb)
    {
        return Color.FromArgb(unchecked((int)0xFF000000) | rgb);
    }
}

internal static class App
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "--self-test") return SelfTest();
        bool startInTray = args.Contains(UserSettings.StartupArgument);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using (var instance = new Mutex(false, @"Local\MeetingReminder-4a15c466"))
        {
            if (!instance.WaitOne(0))
            {
                if (!startInTray)
                    MessageBox.Show("起動済みです。タスクトレイのアイコンから開けます。", "予定リマインダー");
                return 0;
            }
            try
            {
                string folder = UserSettings.DefaultFolder;
                var settings = new UserSettings(folder, Application.ExecutablePath);
                using (var window = new ReminderWindow(new AppointmentStore(Path.Combine(folder, "appointments.xml")), settings))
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
                MessageBox.Show("起動できませんでした。\n" + error.Message, "予定リマインダー", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
            finally { instance.ReleaseMutex(); }
        }
    }

    private static int SelfTest()
    {
        string folder = Path.Combine(Path.GetTempPath(), "MeetingReminderTest-" + Guid.NewGuid().ToString("N"));
        try
        {
            DateTime at = new DateTime(2026, 12, 4, 13, 30, 0);
            var meeting = new Appointment { Id = "1", Title = "定例会議", At = at, Notify = true, Minutes = 10 };
            var store = new AppointmentStore(Path.Combine(folder, "appointments.xml"));
            if (store.Load().Count != 0 || meeting.IsDue(at.AddMinutes(-11)) || !meeting.IsDue(at.AddMinutes(-10))
                || !meeting.IsDue(at) || meeting.IsDue(at.AddMinutes(3))
                || meeting.Message(at.AddMinutes(-10)) != "定例会議 - 10分前です"
                || meeting.Message(at.AddMinutes(-7)) != "定例会議 - 7分前です"
                || meeting.Message(at) != "定例会議 - 開始時刻です") return 10;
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
            return 0;
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }
}

internal sealed class ReminderWindow : Form
{
    private readonly AppointmentStore store;
    private readonly UserSettings settings;
    private static readonly AppPalette Palette = AppPalette.Business;
    private readonly TableLayoutPanel editor;
    private readonly ImageList compactRows;
    private readonly List<PendingReminder> pendingReminders = new List<PendingReminder>();
    private ImageList checkImages;
    private List<Appointment> items;
    private readonly TextBox title = new TextBox();
    private readonly DateTimePicker date = new DateTimePicker();
    private readonly ComboBox schedule = new ComboBox();
    private readonly CheckBox everyDay = new CheckBox();
    private readonly CheckBox[] weekdays = new CheckBox[7];
    private readonly FlowLayoutPanel weekdayRow;
    private const int TimeStep = ReminderClock.StepMinutes;
    private const int TimeSlotCount = 24 * 60 / TimeStep;
    private readonly ComboBox time = new ComboBox();
    private readonly CheckBox notify = new CheckBox();
    private readonly NumericUpDown minutes = new NumericUpDown();
    private readonly ListView list = new ListView();
    private readonly Label status = new Label();
    private readonly Button save;
    private readonly Button edit;
    private readonly Button remove;
    private readonly NotifyIcon tray;
    private readonly ContextMenuStrip trayMenu;
    private readonly System.Windows.Forms.Timer timer;
    private string editingId;
    private bool refreshingList;
    private bool fittingColumns;
    private bool updatingDays;
    private DateTime nextClockCheck;
    private bool exiting;
    private Toast toast;

    public ReminderWindow(AppointmentStore store, UserSettings settings)
    {
        this.store = store;
        this.settings = settings;
        items = store.Load();
        Text = "予定リマインダー";
        Icon = SystemIcons.Information;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(838, 650);
        MinimumSize = new Size(780, 580);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Yu Gothic UI", 10.5f);
        compactRows = RowImageList(18);
        var root = new TableLayoutPanel {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(19, 12, 19, 11)
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 45));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 31));
        Controls.Add(root);
        var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var settingsButton = ButtonOf("設定…", 86, OpenSettings);
        settingsButton.Anchor = AnchorStyles.Right;
        header.Controls.Add(settingsButton, 1, 0);
        root.Controls.Add(header, 0, 0);

        editor = new TableLayoutPanel {
            Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Palette.Surface, Padding = new Padding(12, 7, 12, 7), ColumnCount = 2, RowCount = 6
        };
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 86));
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int row = 0; row < editor.RowCount; row++)
            editor.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        root.Controls.Add(editor, 0, 1);
        editor.Controls.Add(LabelOf("タイトル"), 0, 0);
        title.Dock = DockStyle.Fill;
        title.MaxLength = 100;
        title.BorderStyle = BorderStyle.FixedSingle;
        title.Margin = new Padding(0, 6, 0, 0);
        editor.Controls.Add(title, 1, 0);

        editor.Controls.Add(LabelOf("予定の種類"), 0, 1);
        schedule.DropDownStyle = ComboBoxStyle.DropDownList;
        schedule.DrawMode = DrawMode.OwnerDrawFixed;
        schedule.DrawItem += DrawChoice;
        schedule.Items.AddRange(new object[] { "単発", "繰り返し" });
        schedule.Width = 172;
        schedule.Margin = new Padding(0, 6, 0, 0);
        editor.Controls.Add(Row(schedule), 1, 1);

        var weekdayLabel = LabelOf("曜日");
        editor.Controls.Add(weekdayLabel, 0, 2);
        everyDay.Text = "毎日";
        everyDay.Margin = new Padding(0, 8, 18, 0);
        everyDay.AutoSize = true;
        weekdayRow = Row(everyDay);
        for (int day = 0; day < weekdays.Length; day++)
        {
            var box = new CheckBox { Text = Appointment.DayNames[day].ToString(), AutoSize = true, Margin = new Padding(0, 8, 9, 0) };
            box.AccessibleName = box.Text + "曜日";
            box.CheckedChanged += delegate { SyncEveryDay(); };
            weekdays[day] = box;
            weekdayRow.Controls.Add(box);
        }
        everyDay.CheckedChanged += delegate { if (!updatingDays) SetDays(everyDay.Checked ? Appointment.AllDays : 0); };
        editor.Controls.Add(weekdayRow, 1, 2);

        var dateLabel = LabelOf("日時");
        editor.Controls.Add(dateLabel, 0, 3);
        date.Format = DateTimePickerFormat.Custom;
        date.CustomFormat = "yyyy/MM/dd";
        date.Width = 172;
        time.DropDownStyle = ComboBoxStyle.DropDownList;
        time.DrawMode = DrawMode.OwnerDrawFixed;
        time.DrawItem += DrawChoice;
        time.MaxDropDownItems = 12;
        time.AccessibleName = "開始時刻（5分刻み）";
        for (int slot = 0; slot < TimeSlotCount; slot++)
            time.Items.Add(TimeSpan.FromMinutes(slot * TimeStep).ToString(@"hh\:mm"));
        time.Width = 94;
        date.Margin = time.Margin = new Padding(0, 6, 10, 0);
        editor.Controls.Add(Row(date, time), 1, 3);
        schedule.SelectedIndexChanged += delegate {
            bool repeats = schedule.SelectedIndex == 1;
            root.SuspendLayout();
            editor.SuspendLayout();
            editor.RowStyles[2].Height = repeats ? editor.RowStyles[1].Height : 0;
            weekdayLabel.Visible = weekdayRow.Visible = repeats;
            date.Visible = !repeats;
            dateLabel.Text = repeats ? "開始時刻" : "日時";
            editor.ResumeLayout(true);
            root.ResumeLayout(true);
        };

        editor.Controls.Add(LabelOf("通知"), 0, 4);
        notify.Text = "通知する";
        notify.AutoSize = true;
        notify.Margin = new Padding(0, 8, 14, 0);
        minutes.Minimum = 0;
        minutes.Maximum = 10080;
        minutes.Increment = TimeStep;
        minutes.Width = 88;
        minutes.Margin = new Padding(0, 6, 6, 0);
        var before = LabelOf("分前（0は開始時刻）");
        before.AutoSize = true;
        before.Margin = new Padding(0, 7, 0, 0);
        notify.CheckedChanged += delegate { minutes.Enabled = before.Enabled = notify.Checked; };
        editor.Controls.Add(Row(notify, minutes, before), 1, 4);

        save = ButtonOf("予定を追加", 114, Save, true);
        var clear = ButtonOf("入力をクリア", 110, ResetEditor);
        editor.Controls.Add(Row(save, clear), 1, 5);

        var listBar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        listBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        listBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var listHeading = LabelOf("登録した予定");
        listHeading.Font = new Font(Font, FontStyle.Bold);
        listBar.Controls.Add(listHeading, 0, 0);
        edit = ButtonOf("編集", 65, EditSelected);
        remove = ButtonOf("削除", 65, DeleteSelected);
        var sampleButton = ButtonOf("通知を試す", 104, TryNotification);
        var actions = Row(edit, remove, sampleButton);
        actions.AutoSize = true;
        listBar.Controls.Add(actions, 1, 0);
        root.Controls.Add(listBar, 0, 2);

        list.Dock = DockStyle.Fill;
        list.Margin = Padding.Empty;
        list.View = View.Details;
        list.UseCompatibleStateImageBehavior = false;
        list.CheckBoxes = true;
        list.FullRowSelect = true;
        list.MultiSelect = false;
        list.HideSelection = false;
        list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
        list.DrawColumnHeader += delegate(object sender, DrawListViewColumnHeaderEventArgs e) {
            if (e.Bounds.Width < 1 || e.Bounds.Height < 1) return;
            using (var fill = new SolidBrush(Palette.Header))
                e.Graphics.FillRectangle(fill, e.Bounds);
            using (var border = new Pen(Palette.Border))
            {
                e.Graphics.DrawLine(border, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
                e.Graphics.DrawLine(border, e.Bounds.Right - 1, e.Bounds.Top, e.Bounds.Right - 1, e.Bounds.Bottom);
            }
            TextRenderer.DrawText(e.Graphics, e.Header.Text, list.Font, Rectangle.Inflate(e.Bounds, -6, 0),
                Palette.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        };
        list.DrawItem += delegate(object sender, DrawListViewItemEventArgs e) { e.DrawDefault = true; };
        list.DrawSubItem += delegate(object sender, DrawListViewSubItemEventArgs e) { e.DrawDefault = true; };
        list.Columns.Add("通知", 61);
        list.Columns.Add("日程", 145);
        list.Columns.Add("時間", 80);
        list.Columns.Add("タイトル", 260);
        list.Columns.Add("通知時刻", 104);
        list.ColumnWidthChanged += delegate(object sender, ColumnWidthChangedEventArgs change) {
            if (change.ColumnIndex != 0) return;
            CenterCheckboxes();
            FitColumns();
        };
        list.ItemCheck += SetNotification;
        list.SelectedIndexChanged += delegate { edit.Enabled = remove.Enabled = list.SelectedItems.Count > 0; };
        list.DoubleClick += delegate { if (list.SelectedItems.Count > 0) EditSelected(); };
        list.OwnerDraw = true;
        list.BorderStyle = BorderStyle.FixedSingle;
        list.GridLines = true;
        list.SmallImageList = compactRows;
        list.ClientSizeChanged += delegate {
            if (list.IsHandleCreated) list.BeginInvoke((Action)FitColumns);
        };
        root.Controls.Add(list, 0, 3);

        status.Dock = DockStyle.Fill;
        status.TextAlign = ContentAlignment.MiddleLeft;
        root.Controls.Add(status, 0, 4);

        trayMenu = new ContextMenuStrip();
        trayMenu.Items.Add("予定リマインダーを開く", null, delegate { RestoreWindow(); });
        trayMenu.Items.Add("設定…", null, delegate { RestoreWindow(); OpenSettings(); });
        trayMenu.Items.Add("終了", null, delegate { exiting = true; Close(); });
        tray = new NotifyIcon { Icon = Icon, Visible = true, Text = Text, ContextMenuStrip = trayMenu };
        tray.DoubleClick += delegate { RestoreWindow(); };
        timer = new System.Windows.Forms.Timer();
        timer.Tick += delegate {
            DateTime now = DateTime.Now;
            if (now >= nextClockCheck) RestartClock();
            else ScheduleNextCheck(now);
        };

        ResetEditor();
        ApplyColors(this);
        CenterCheckboxes();
        status.ForeColor = Palette.Muted;
        trayMenu.BackColor = Palette.Surface;
        foreach (ToolStripItem item in trayMenu.Items) item.ForeColor = Palette.Text;
        RefreshList();
        Shown += delegate { FitColumns(); title.Focus(); RestartClock(); };
        SystemEvents.TimeChanged += OnSystemTimeChanged;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        FormClosed += delegate {
            compactRows.Dispose();
            if (checkImages != null) checkImages.Dispose();
        };
    }

    public void StartInTray(ApplicationContext context)
    {
        // A window handle lets FormClosed end the message loop even if the window was never shown.
        var handle = Handle;
        FormClosed += delegate { context.ExitThread(); };
        BeginInvoke((Action)RestartClock);
    }

    private void ScheduleNextCheck(DateTime checkedAt)
    {
        timer.Stop();
        nextClockCheck = ReminderClock.NextCheckAfter(checkedAt);
        double wait = Math.Ceiling((nextClockCheck - DateTime.Now).TotalMilliseconds);
        timer.Interval = (int)Math.Max(1, Math.Min(ReminderClock.StepMinutes * 60000, wait));
        timer.Start();
    }

    private void RestartClock()
    {
        if (exiting || IsDisposed) return;
        timer.Stop();
        DateTime now = DateTime.Now;
        if (Visible && WindowState != FormWindowState.Minimized) RefreshList();
        CheckReminders(now);
        ScheduleNextCheck(now);
    }

    private void OnSystemTimeChanged(object sender, EventArgs e)
    {
        PostClockRestart();
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume) PostClockRestart();
    }

    private void PostClockRestart()
    {
        if (!IsHandleCreated || IsDisposed) return;
        try { BeginInvoke((Action)RestartClock); }
        catch (InvalidOperationException)
        {
            // Windows may close the handle before this system event reaches the UI thread.
            if (IsHandleCreated && !IsDisposed) throw;
        }
    }

    private void TryNotification()
    {
        DateTime now = DateTime.Now;
        ShowToast(new Appointment { Title = "定例会議" }, now.AddMinutes(10), now);
    }

    private void OpenSettings()
    {
        using (var dialog = new Form {
            Text = "設定", Font = Font, StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false,
            ShowInTaskbar = false, ClientSize = new Size(478, 157), AutoScaleMode = AutoScaleMode.Dpi
        })
        {
            var pane = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20, 12, 20, 12), ColumnCount = 1, RowCount = 3 };
            pane.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            pane.RowStyles.Add(new RowStyle(SizeType.Absolute, 37));
            pane.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            pane.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            var startup = new CheckBox { Text = "Windowsへのサインイン時に起動する", Dock = DockStyle.Fill };
            try { startup.Checked = settings.StartsAtSignIn; }
            catch (Exception error)
            {
                if (!IsSettingsError(error)) throw;
                startup.Enabled = false;
            }
            var tip = LabelOf(startup.Enabled
                ? "自動起動したときは、タスクトレイで通知を待機します。"
                : "このアカウントの自動起動設定を読み取れませんでした。");
            var saveSettings = ButtonOf("保存", 90, delegate {
                try
                {
                    if (startup.Enabled && (startup.Checked || settings.StartsAtSignIn))
                        settings.SetStartAtSignIn(startup.Checked);
                    dialog.DialogResult = DialogResult.OK;
                }
                catch (Exception error)
                {
                    if (!IsSettingsError(error)) throw;
                    MessageBox.Show(dialog, "設定を保存できませんでした。\n" + error.Message, dialog.Text,
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }, true);
            var cancel = ButtonOf("キャンセル", 100, delegate { dialog.DialogResult = DialogResult.Cancel; });
            pane.Controls.Add(startup, 0, 0);
            pane.Controls.Add(tip, 0, 1);
            pane.Controls.Add(Row(saveSettings, cancel), 0, 2);
            dialog.Controls.Add(pane);
            dialog.AcceptButton = saveSettings;
            dialog.CancelButton = cancel;
            ApplyColors(dialog);
            dialog.ShowDialog(this);
        }
    }

    private static bool IsSettingsError(Exception error)
    {
        return error is IOException || error is UnauthorizedAccessException || error is System.Security.SecurityException;
    }

    private static void ApplyColors(Control control)
    {
        if (control is Form) control.BackColor = Palette.Window;
        if (!(control is CommandButton)) control.ForeColor = Palette.Text;
        if (control is TextBox || control is ComboBox || control is ListView || control is NumericUpDown)
            control.BackColor = Palette.Field;
        var choice = control as ComboBox;
        if (choice != null) choice.FlatStyle = FlatStyle.Flat;
        var picker = control as DateTimePicker;
        if (picker != null)
        {
            picker.CalendarMonthBackground = Palette.Field;
            picker.CalendarForeColor = Palette.Text;
        }
        foreach (Control child in control.Controls) ApplyColors(child);
    }

    private static ImageList RowImageList(int height)
    {
        // WinForms uses the small image list's height to size details-view rows.
        var images = new ImageList { ImageSize = new Size(1, height), ColorDepth = ColorDepth.Depth32Bit };
        using (var bitmap = new Bitmap(1, height))
        {
            images.Images.Add(bitmap, Color.Transparent);
            var handle = images.Handle;
        }
        return images;
    }

    private void CenterCheckboxes()
    {
        const int nativeInset = 4;
        int width = Math.Max(16, Math.Min(256, list.Columns[0].Width - nativeInset * 2));
        if (checkImages != null && checkImages.ImageSize.Width == width) return;
        const int imageHeight = 16;
        var images = new ImageList { ImageSize = new Size(width, imageHeight), ColorDepth = ColorDepth.Depth32Bit };
        using (var empty = CheckboxImage(width, imageHeight, CheckBoxState.UncheckedNormal))
        using (var marked = CheckboxImage(width, imageHeight, CheckBoxState.CheckedNormal))
        {
            images.Images.Add(empty);
            images.Images.Add(marked);
            var handle = images.Handle;
        }
        var previousImages = checkImages;
        checkImages = images;
        bool wasRefreshing = refreshingList;
        refreshingList = true;
        try { list.StateImageList = checkImages; }
        finally { refreshingList = wasRefreshing; }
        if (previousImages != null) previousImages.Dispose();
    }

    private static Bitmap CheckboxImage(int width, int height, CheckBoxState state)
    {
        var bitmap = new Bitmap(width, height);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            Size glyph = CheckBoxRenderer.GetGlyphSize(graphics, state);
            CheckBoxRenderer.DrawCheckBox(graphics, new Point((width - glyph.Width) / 2, (height - glyph.Height) / 2), state);
        }
        return bitmap;
    }

    private static void DrawChoice(object sender, DrawItemEventArgs e)
    {
        var choice = (ComboBox)sender;
        if (e.Index < 0) return;
        bool selected = (e.State & DrawItemState.Selected) != 0
            && (e.State & DrawItemState.ComboBoxEdit) == 0;
        Color fill = selected ? Palette.Accent : choice.BackColor;
        using (var brush = new SolidBrush(fill)) e.Graphics.FillRectangle(brush, e.Bounds);
        var area = Rectangle.Inflate(e.Bounds, -3, 0);
        TextRenderer.DrawText(e.Graphics, choice.GetItemText(choice.Items[e.Index]), choice.Font, area,
            selected ? Palette.OnAccent : choice.ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        e.DrawFocusRectangle();
    }

    private static Label LabelOf(string text)
    {
        return new Label { Text = text, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Margin = Padding.Empty };
    }

    private static FlowLayoutPanel Row(params Control[] controls)
    {
        var row = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
        row.Controls.AddRange(controls);
        return row;
    }

    private static Button ButtonOf(string text, int width, Action action, bool primary = false)
    {
        var button = new CommandButton {
            Text = text, Width = width, Height = 31, Margin = new Padding(0, 5, 7, 0), FlatStyle = FlatStyle.Flat,
            BackColor = primary ? Palette.Accent : Palette.Field, ForeColor = primary ? Palette.OnAccent : Palette.Text
        };
        button.FlatAppearance.BorderColor = primary ? Palette.Accent : Palette.Border;
        button.Click += delegate { action(); };
        return button;
    }

    private sealed class CommandButton : Button
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            if (Enabled)
            {
                base.OnPaint(e);
                return;
            }
            using (var fill = new SolidBrush(BackColor))
                e.Graphics.FillRectangle(fill, ClientRectangle);
            ControlPaint.DrawBorder(e.Graphics, ClientRectangle, FlatAppearance.BorderColor, ButtonBorderStyle.Solid);
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Palette.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    private void ResetEditor()
    {
        editingId = null;
        title.Clear();
        schedule.SelectedIndex = 0;
        SetDays(0);
        DateTime nextHour = DateTime.Today.AddHours(DateTime.Now.Hour + 1);
        date.Value = nextHour.Date;
        SelectTime(nextHour);
        notify.Checked = true;
        minutes.Value = 10;
        save.Text = "予定を追加";
    }

    private void Save()
    {
        string name = title.Text.Trim();
        if (name.Length == 0) { status.Text = "タイトルを入力してください。"; title.Focus(); return; }
        var previous = items.FirstOrDefault(item => item.Id == editingId);
        bool repeats = schedule.SelectedIndex == 1;
        int repeatDays = repeats ? CheckedDays() : 0;
        if (repeats && repeatDays == 0)
        {
            status.Text = "毎日、または曜日を1つ以上選んでください。";
            everyDay.Focus();
            return;
        }
        var selectedTime = TimeSpan.ParseExact((string)time.SelectedItem, @"hh\:mm", System.Globalization.CultureInfo.InvariantCulture);
        DateTime at = (repeats ? DateTime.Today : date.Value.Date).Add(selectedTime);
        if (!repeats && at <= DateTime.Now) { status.Text = "未来の日時を指定してください。"; time.Focus(); return; }
        bool sameStart = previous != null && previous.RepeatDays == repeatDays
            && (repeats ? previous.At.TimeOfDay == at.TimeOfDay : previous.At == at);
        if (at.Minute % TimeStep != 0 && !sameStart)
        {
            status.Text = "開始時刻は5分刻みで選んでください。";
            time.Focus();
            return;
        }
        int lead = (int)minutes.Value;
        if (lead % TimeStep != 0 && (previous == null || previous.Minutes != lead))
        {
            status.Text = "通知までの分数は5分刻みで入力してください。";
            minutes.Focus();
            return;
        }
        var revised = new Appointment {
            Id = editingId ?? Guid.NewGuid().ToString("N"), Title = name, At = at,
            Notify = notify.Checked, Minutes = lead, RepeatDays = repeatDays
        };
        if (sameStart && previous.Minutes == lead)
        {
            revised.Notified = previous.Notified;
            revised.LastNotifiedAt = previous.LastNotifiedAt;
        }
        var next = items.Where(item => item.Id != revised.Id).ToList();
        next.Add(revised);
        if (!Commit(next)) return;
        if (!revised.Notify) pendingReminders.RemoveAll(reminder => reminder.Schedule.Id == revised.Id);
        ResetEditor();
        RefreshList();
        status.Text = "「" + name + "」を保存しました。";
        CheckReminders(DateTime.Now);
    }

    private Appointment Selected()
    {
        return list.SelectedItems.Count == 0 ? null : (Appointment)list.SelectedItems[0].Tag;
    }

    private void EditSelected()
    {
        var item = Selected();
        if (item == null) return;
        editingId = item.Id;
        title.Text = item.Title;
        schedule.SelectedIndex = item.RepeatDays == 0 ? 0 : 1;
        SetDays(item.RepeatDays);
        date.Value = item.At;
        SelectTime(item.At);
        notify.Checked = item.Notify;
        minutes.Value = item.Minutes;
        save.Text = "変更を保存";
        title.Focus();
    }

    private void SetDays(int days)
    {
        updatingDays = true;
        for (int day = 0; day < weekdays.Length; day++)
            weekdays[day].Checked = (days & (1 << day)) != 0;
        everyDay.Checked = days == Appointment.AllDays;
        updatingDays = false;
    }

    private int CheckedDays()
    {
        int days = 0;
        for (int day = 0; day < weekdays.Length; day++)
            if (weekdays[day].Checked) days |= 1 << day;
        return days;
    }

    private void SyncEveryDay()
    {
        if (updatingDays) return;
        updatingDays = true;
        everyDay.Checked = CheckedDays() == Appointment.AllDays;
        updatingDays = false;
    }

    private void SelectTime(DateTime at)
    {
        if (time.Items.Count > TimeSlotCount) time.Items.RemoveAt(TimeSlotCount);
        if (at.Minute % TimeStep == 0)
            time.SelectedIndex = (at.Hour * 60 + at.Minute) / TimeStep;
        else
            time.SelectedIndex = time.Items.Add(at.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture));
    }

    private void SetNotification(object sender, ItemCheckEventArgs change)
    {
        if (refreshingList || change.NewValue == change.CurrentValue) return;
        var item = (Appointment)list.Items[change.Index].Tag;
        bool previous = item.Notify;
        bool enabled = change.NewValue == CheckState.Checked;
        if (previous == enabled) return;
        item.Notify = enabled;
        if (!Commit(items))
        {
            item.Notify = previous;
            change.NewValue = change.CurrentValue;
            return;
        }
        if (editingId == item.Id) notify.Checked = item.Notify;
        if (!item.Notify) pendingReminders.RemoveAll(reminder => reminder.Schedule.Id == item.Id);
        else if (IsHandleCreated) BeginInvoke((Action)delegate { if (!exiting) CheckReminders(DateTime.Now); });
        status.Text = "「" + item.Title + "」の通知を" + (item.Notify ? "オン" : "オフ") + "にしました。";
    }

    private void DeleteSelected()
    {
        var item = Selected();
        if (item == null || MessageBox.Show(this, "「" + item.Title + "」を削除しますか？", Text,
            MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        if (!Commit(items.Where(entry => entry.Id != item.Id).ToList())) return;
        pendingReminders.RemoveAll(reminder => reminder.Schedule.Id == item.Id);
        if (editingId == item.Id) ResetEditor();
        RefreshList();
        status.Text = "予定を削除しました。";
    }

    private bool Commit(List<Appointment> next)
    {
        try { store.Save(next); }
        catch (IOException error) { status.Text = "保存できませんでした。 " + error.Message; return false; }
        catch (UnauthorizedAccessException error) { status.Text = "保存できませんでした。 " + error.Message; return false; }
        items = next;
        return true;
    }

    private void RefreshList()
    {
        var selected = Selected();
        DateTime now = DateTime.Now;
        refreshingList = true;
        list.BeginUpdate();
        list.Items.Clear();
        var scheduleRows = items.Select(item => new { Item = item, Start = item.NextStart(now) })
            .OrderBy(row => row.Start < now).ThenBy(row => row.Start);
        foreach (var entry in scheduleRows)
        {
            var item = entry.Item;
            string notice = item.Minutes == 0 ? "開始時刻" : item.Minutes + "分前";
            string timeLabel = item.At.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);
            var row = new ListViewItem(new[] { "", item.ScheduleLabel(), timeLabel, item.Title, notice });
            row.Tag = item;
            row.Checked = item.Notify;
            list.Items.Add(row);
            if (selected != null && selected.Id == item.Id) row.Selected = true;
        }
        list.EndUpdate();
        FitColumns();
        refreshingList = false;
        edit.Enabled = remove.Enabled = list.SelectedItems.Count > 0;
        status.Text = items.Count == 0 ? "登録した予定はここに表示されます。" : "一覧のチェックで通知を切り替えられます。";
    }

    private void FitColumns()
    {
        if (fittingColumns || !list.IsHandleCreated) return;
        fittingColumns = true;
        try
        {
            const int titleColumn = 3;
            const int noticeColumn = 4;
            int available = list.ClientSize.Width;
            int fixedWidth = list.Columns[0].Width + list.Columns[1].Width + list.Columns[2].Width;
            int titleWidth = Math.Max(110, available - fixedWidth - 126);
            int noticeWidth = Math.Max(104, available - fixedWidth - titleWidth);
            if (list.Columns[noticeColumn].Width > noticeWidth) list.Columns[noticeColumn].Width = noticeWidth;
            if (list.Columns[titleColumn].Width != titleWidth) list.Columns[titleColumn].Width = titleWidth;
            if (list.Columns[noticeColumn].Width < noticeWidth) list.Columns[noticeColumn].Width = noticeWidth;
        }
        finally { fittingColumns = false; }
    }

    private sealed class PendingReminder
    {
        public readonly Appointment Schedule;
        public readonly DateTime Start;

        public PendingReminder(Appointment schedule, DateTime start)
        {
            Schedule = schedule;
            Start = start;
        }

        public bool Matches(Appointment current)
        {
            if (current == null || !current.Notify || current.Id != Schedule.Id
                || current.Minutes != Schedule.Minutes || current.RepeatDays != Schedule.RepeatDays) return false;
            if (current.RepeatDays == 0) return !current.Notified && current.At == Start;
            return current.At.TimeOfDay == Start.TimeOfDay
                && (!current.LastNotifiedAt.HasValue || current.LastNotifiedAt.Value < Start);
        }
    }

    private void CheckReminders(DateTime now)
    {
        var due = items.Select(item => new { Item = item, Start = item.DueStart(now) })
            .Where(entry => entry.Start.HasValue).OrderBy(entry => entry.Start);
        foreach (var entry in due)
        {
            DateTime start = entry.Start.Value;
            if (!pendingReminders.Any(reminder => reminder.Start == start && reminder.Matches(entry.Item)))
                pendingReminders.Add(new PendingReminder(entry.Item, start));
        }

        ShowNextReminder(now);
    }

    private void ShowNextReminder(DateTime now)
    {
        if (toast != null || exiting) return;
        while (pendingReminders.Count > 0)
        {
            var next = pendingReminders[0];
            pendingReminders.RemoveAt(0);
            var appointment = items.FirstOrDefault(item => item.Id == next.Schedule.Id);
            if (!next.Matches(appointment)) continue;
            if (appointment.RepeatDays == 0) appointment.Notified = true;
            else appointment.LastNotifiedAt = next.Start;
            Commit(items);
            ShowToast(appointment, next.Start, now);
            return;
        }
    }

    private void ShowToast(Appointment item, DateTime start, DateTime now)
    {
        if (toast != null) return;
        string format = start.Date == now.Date ? "HH:mm" : "MM/dd (ddd) HH:mm";
        string detail = start.ToString(format, System.Globalization.CultureInfo.GetCultureInfo("ja-JP"));
        string message = now >= start.AddMinutes(1) ? item.Title + " - 開始時刻を過ぎました" : item.Message(now, start);
        var popup = new Toast(message, "開始 " + detail, RestoreWindow);
        toast = popup;
        popup.FormClosed += delegate {
            toast = null;
            if (!exiting && pendingReminders.Count > 0)
                BeginInvoke((Action)delegate { ShowNextReminder(DateTime.Now); });
        };
        popup.Show();
        System.Media.SystemSounds.Asterisk.Play();
    }

    private void RestoreWindow()
    {
        Show();
        WindowState = FormWindowState.Normal;
        RefreshList();
        Activate();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (!exiting && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        exiting = true;
        SystemEvents.TimeChanged -= OnSystemTimeChanged;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        timer.Dispose();
        if (toast != null) toast.Close();
        tray.Visible = false;
        tray.Dispose();
        trayMenu.Dispose();
    }

    private sealed class Toast : Form
    {
        public Toast(string message, string detail, Action open)
        {
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Yu Gothic UI", 10.5f);
            ClientSize = new Size(378, 138);
            BackColor = Palette.Surface;
            ForeColor = Palette.Text;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            FormBorderStyle = FormBorderStyle.None;
            Paint += delegate(object sender, PaintEventArgs e) {
                ControlPaint.DrawBorder(e.Graphics, ClientRectangle, Palette.Border, ButtonBorderStyle.Solid);
            };
            var dismiss = new Button { Text = "×", AccessibleName = "閉じる", Location = new Point(333, 9), Size = new Size(36, 29), FlatStyle = FlatStyle.Flat, ForeColor = ForeColor, BackColor = Color.Transparent };
            dismiss.FlatAppearance.BorderSize = 0;
            dismiss.Click += delegate { Close(); };
            Controls.Add(dismiss);
            var caption = new Label { Text = "予定リマインダー", Location = new Point(17, 13), Size = new Size(304, 21), ForeColor = Palette.Muted, BackColor = Color.Transparent };
            var text = new Label { Text = message, Location = new Point(17, 41), Size = new Size(343, 58), Font = new Font(Font.FontFamily, 13, FontStyle.Bold), AutoEllipsis = true, Cursor = Cursors.Hand, BackColor = Color.Transparent };
            var at = new Label { Text = detail, Location = new Point(17, 106), Size = new Size(343, 23), ForeColor = Palette.Muted, BackColor = Color.Transparent };
            text.Click += delegate { open(); };
            Controls.AddRange(new Control[] { caption, text, at });
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override void OnLoad(EventArgs e)
        {
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(area.Right - Width - 14, area.Bottom - Height - 14);
            base.OnLoad(e);
        }
    }
}
