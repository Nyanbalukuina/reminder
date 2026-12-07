using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;
using CheckBoxState = System.Windows.Forms.VisualStyles.CheckBoxState;

namespace Reminder.UI
{
    internal sealed class ReminderWindow : Form
    {
        private readonly AppointmentStore store;
        private readonly UserSettings settings;
        private readonly List<Action> languageUpdates = new List<Action>();
        private UiText text;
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

        public ReminderWindow(AppointmentStore store, UserSettings settings, Icon icon, Icon trayIcon)
        {
            this.store = store;
            this.settings = settings;
            text = new UiText(settings.LanguageCode);
            items = store.Load();
            Text = App.DisplayName;
            Icon = icon;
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
            var settingsButton = ButtonOf(TextKey.SettingsMenu, 92, OpenSettings);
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
            editor.Controls.Add(LabelOf(TextKey.Title), 0, 0);
            title.Dock = DockStyle.Fill;
            title.MaxLength = 100;
            title.BorderStyle = BorderStyle.FixedSingle;
            title.Margin = new Padding(0, 6, 0, 0);
            editor.Controls.Add(title, 1, 0);

            editor.Controls.Add(LabelOf(TextKey.Type), 0, 1);
            schedule.DropDownStyle = ComboBoxStyle.DropDownList;
            schedule.DrawMode = DrawMode.OwnerDrawFixed;
            schedule.DrawItem += DrawChoice;
            Localize(delegate {
                int selected = schedule.SelectedIndex;
                schedule.BeginUpdate();
                schedule.Items.Clear();
                schedule.Items.AddRange(new object[] { text[TextKey.Once], text[TextKey.Repeating] });
                schedule.SelectedIndex = selected;
                schedule.EndUpdate();
            });
            schedule.Width = 172;
            schedule.Margin = new Padding(0, 6, 0, 0);
            editor.Controls.Add(Row(schedule), 1, 1);

            var weekdayLabel = LabelOf(TextKey.Weekdays);
            editor.Controls.Add(weekdayLabel, 0, 2);
            Localize(delegate { everyDay.Text = text[TextKey.EveryDay]; });
            everyDay.Margin = new Padding(0, 8, 18, 0);
            everyDay.AutoSize = true;
            weekdayRow = Row(everyDay);
            for (int day = 0; day < weekdays.Length; day++)
            {
                int dayIndex = day;
                var box = new CheckBox { AutoSize = true, Margin = new Padding(0, 8, 9, 0) };
                Localize(delegate {
                    box.Text = text.ShortDay(dayIndex);
                    box.AccessibleName = text.FullDay(dayIndex);
                });
                box.CheckedChanged += delegate { SyncEveryDay(); };
                weekdays[day] = box;
                weekdayRow.Controls.Add(box);
            }
            everyDay.CheckedChanged += delegate { if (!updatingDays) SetDays(everyDay.Checked ? Appointment.AllDays : 0); };
            editor.Controls.Add(weekdayRow, 1, 2);

            var dateLabel = LabelOf("");
            Localize(delegate { dateLabel.Text = text[schedule.SelectedIndex == 1 ? TextKey.StartTime : TextKey.DateAndTime]; });
            editor.Controls.Add(dateLabel, 0, 3);
            date.Format = DateTimePickerFormat.Custom;
            date.CustomFormat = "yyyy/MM/dd";
            date.Width = 172;
            time.DropDownStyle = ComboBoxStyle.DropDownList;
            time.DrawMode = DrawMode.OwnerDrawFixed;
            time.DrawItem += DrawChoice;
            time.MaxDropDownItems = 12;
            Localize(delegate { time.AccessibleName = text[TextKey.StartTimeStep]; });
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
                dateLabel.Text = text[repeats ? TextKey.StartTime : TextKey.DateAndTime];
                editor.ResumeLayout(true);
                root.ResumeLayout(true);
            };

            editor.Controls.Add(LabelOf(TextKey.Notify), 0, 4);
            Localize(delegate { notify.Text = text[TextKey.EnableNotification]; });
            notify.AutoSize = true;
            notify.Margin = new Padding(0, 8, 14, 0);
            minutes.Minimum = 0;
            minutes.Maximum = 10080;
            minutes.Increment = TimeStep;
            minutes.Width = 88;
            minutes.Margin = new Padding(0, 6, 6, 0);
            var before = LabelOf(TextKey.LeadTimeHint);
            before.AutoSize = true;
            before.Margin = new Padding(0, 7, 0, 0);
            notify.CheckedChanged += delegate { minutes.Enabled = before.Enabled = notify.Checked; };
            editor.Controls.Add(Row(notify, minutes, before), 1, 4);

            save = ButtonOf("", 125, Save, true);
            Localize(delegate { save.Text = text[editingId == null ? TextKey.Add : TextKey.SaveChanges]; });
            var clear = ButtonOf(TextKey.Clear, 110, ResetEditor);
            editor.Controls.Add(Row(save, clear), 1, 5);

            var listBar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
            listBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            listBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var listHeading = LabelOf(TextKey.SavedReminders);
            listHeading.Font = new Font(Font, FontStyle.Bold);
            listBar.Controls.Add(listHeading, 0, 0);
            edit = ButtonOf(TextKey.Edit, 65, EditSelected);
            remove = ButtonOf(TextKey.Delete, 65, DeleteSelected);
            var sampleButton = ButtonOf(TextKey.TryNotification, 126, TryNotification);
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
            AddColumn(TextKey.Notify, 61);
            AddColumn(TextKey.Schedule, 181);
            AddColumn(TextKey.Time, 80);
            AddColumn(TextKey.Title, 260);
            AddColumn(TextKey.NotificationTime, 104);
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
            var open = trayMenu.Items.Add("", null, delegate { RestoreWindow(); });
            var options = trayMenu.Items.Add("", null, delegate { RestoreWindow(); OpenSettings(); });
            var exit = trayMenu.Items.Add("", null, delegate { exiting = true; Close(); });
            Localize(delegate {
                open.Text = text.Format(TextKey.OpenApp, App.DisplayName);
                options.Text = text[TextKey.SettingsMenu];
                exit.Text = text[TextKey.Exit];
            });
            tray = new NotifyIcon { Icon = trayIcon, Visible = true, Text = Text, ContextMenuStrip = trayMenu };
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
            ShowToast(new Appointment { Title = text[TextKey.SampleMeeting] }, now.AddMinutes(10), now);
        }

        private void OpenSettings()
        {
            using (var dialog = new Form {
                Text = text[TextKey.Settings], Font = Font, StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false,
                ShowInTaskbar = false, ClientSize = new Size(478, 195), AutoScaleMode = AutoScaleMode.Dpi
            })
            {
                var pane = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20, 12, 20, 12), ColumnCount = 1, RowCount = 4 };
                pane.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                pane.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
                pane.RowStyles.Add(new RowStyle(SizeType.Absolute, 37));
                pane.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                pane.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
                var languageLabel = LabelOf(text[TextKey.Language]);
                languageLabel.AutoSize = true;
                languageLabel.Margin = new Padding(0, 8, 14, 0);
                var languageChoice = new ComboBox {
                    AccessibleName = languageLabel.Text, DropDownStyle = ComboBoxStyle.DropDownList,
                    Width = 160, Margin = new Padding(0, 5, 0, 0)
                };
                languageChoice.Items.AddRange(UiText.LanguageNames);
                languageChoice.SelectedIndex = text.LanguageIndex;
                var startup = new CheckBox { Text = text[TextKey.RunAtSignIn], Dock = DockStyle.Fill };
                try { startup.Checked = settings.StartsAtSignIn; }
                catch (Exception error)
                {
                    if (!IsSettingsError(error)) throw;
                    startup.Enabled = false;
                }
                var tip = LabelOf(text[startup.Enabled ? TextKey.StartupHint : TextKey.StartupReadError]);
                var saveSettings = ButtonOf(text[TextKey.Save], 90, delegate {
                    try
                    {
                        if (startup.Enabled && (startup.Checked || settings.StartsAtSignIn))
                            settings.SetStartAtSignIn(startup.Checked);
                        if (languageChoice.SelectedIndex != text.LanguageIndex)
                        {
                            string code = UiText.CodeAt(languageChoice.SelectedIndex);
                            settings.SetLanguage(code);
                            ApplyLanguage(code);
                        }
                        dialog.DialogResult = DialogResult.OK;
                    }
                    catch (Exception error)
                    {
                        if (!IsSettingsError(error)) throw;
                        MessageBox.Show(dialog, text.Format(TextKey.SettingsError, error.Message), dialog.Text,
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }, true);
                var cancel = ButtonOf(text[TextKey.Cancel], 100, delegate { dialog.DialogResult = DialogResult.Cancel; });
                pane.Controls.Add(Row(languageLabel, languageChoice), 0, 0);
                pane.Controls.Add(startup, 0, 1);
                pane.Controls.Add(tip, 0, 2);
                pane.Controls.Add(Row(saveSettings, cancel), 0, 3);
                dialog.Controls.Add(pane);
                dialog.AcceptButton = saveSettings;
                dialog.CancelButton = cancel;
                ApplyColors(dialog);
                dialog.ShowDialog(this);
            }
        }

        private void Localize(Action update)
        {
            languageUpdates.Add(update);
            update();
        }

        private void ApplyLanguage(string code)
        {
            text = new UiText(code);
            SuspendLayout();
            try
            {
                foreach (Action update in languageUpdates) update();
            }
            finally { ResumeLayout(true); }
            RefreshList();
        }

        private void AddColumn(TextKey key, int width)
        {
            var column = list.Columns.Add("", width);
            Localize(delegate { column.Text = text[key]; });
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

        private Label LabelOf(TextKey key)
        {
            var label = LabelOf("");
            Localize(delegate { label.Text = text[key]; });
            return label;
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

        private Button ButtonOf(TextKey key, int width, Action action)
        {
            var button = ButtonOf("", width, action);
            Localize(delegate { button.Text = text[key]; });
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
            save.Text = text[TextKey.Add];
        }

        private void Save()
        {
            string name = title.Text.Trim();
            if (name.Length == 0) { status.Text = text[TextKey.TitleRequired]; title.Focus(); return; }
            var previous = items.FirstOrDefault(item => item.Id == editingId);
            bool repeats = schedule.SelectedIndex == 1;
            int repeatDays = repeats ? CheckedDays() : 0;
            if (repeats && repeatDays == 0)
            {
                status.Text = text[TextKey.DaysRequired];
                everyDay.Focus();
                return;
            }
            var selectedTime = TimeSpan.ParseExact((string)time.SelectedItem, @"hh\:mm", System.Globalization.CultureInfo.InvariantCulture);
            DateTime at = (repeats ? DateTime.Today : date.Value.Date).Add(selectedTime);
            if (!repeats && at <= DateTime.Now) { status.Text = text[TextKey.FutureRequired]; time.Focus(); return; }
            bool sameStart = previous != null && previous.RepeatDays == repeatDays
                && (repeats ? previous.At.TimeOfDay == at.TimeOfDay : previous.At == at);
            if (at.Minute % TimeStep != 0 && !sameStart)
            {
                status.Text = text[TextKey.TimeStepRequired];
                time.Focus();
                return;
            }
            int lead = (int)minutes.Value;
            if (lead % TimeStep != 0 && (previous == null || previous.Minutes != lead))
            {
                status.Text = text[TextKey.LeadStepRequired];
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
            status.Text = text.Format(TextKey.Saved, name);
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
            save.Text = text[TextKey.SaveChanges];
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
            status.Text = text.Format(item.Notify ? TextKey.NotificationsOn : TextKey.NotificationsOff, item.Title);
        }

        private void DeleteSelected()
        {
            var item = Selected();
            if (item == null || !ConfirmDeletion(item.Title)) return;
            if (!Commit(items.Where(entry => entry.Id != item.Id).ToList())) return;
            pendingReminders.RemoveAll(reminder => reminder.Schedule.Id == item.Id);
            if (editingId == item.Id) ResetEditor();
            RefreshList();
            status.Text = text[TextKey.Deleted];
        }

        private bool ConfirmDeletion(string title)
        {
            using (var dialog = new Form {
                Text = Text, Font = Font, StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false,
                ShowInTaskbar = false, ClientSize = new Size(440, 112), AutoScaleMode = AutoScaleMode.Dpi,
                AutoSize = true
            })
            {
                var pane = new TableLayoutPanel {
                    Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(20, 16, 20, 16),
                    ColumnCount = 1, RowCount = 2
                };
                var prompt = LabelOf(text.Format(TextKey.ConfirmDelete, title));
                prompt.AutoSize = true;
                prompt.MaximumSize = new Size(400, 0);
                prompt.Margin = new Padding(0, 0, 0, 8);
                prompt.UseMnemonic = false;
                var confirm = ButtonOf(text[TextKey.Confirm], 100, delegate { dialog.DialogResult = DialogResult.OK; });
                var cancel = ButtonOf(text[TextKey.Cancel], 100, delegate { dialog.DialogResult = DialogResult.Cancel; });
                var buttons = Row(confirm, cancel);
                buttons.AutoSize = true;
                pane.Controls.Add(prompt, 0, 0);
                pane.Controls.Add(buttons, 0, 1);
                dialog.Controls.Add(pane);
                dialog.AcceptButton = cancel;
                dialog.CancelButton = cancel;
                dialog.ActiveControl = cancel;
                ApplyColors(dialog);
                return dialog.ShowDialog(this) == DialogResult.OK;
            }
        }

        private bool Commit(List<Appointment> next)
        {
            try { store.Save(next); }
            catch (IOException error) { status.Text = text.Format(TextKey.SaveError, error.Message); return false; }
            catch (UnauthorizedAccessException error) { status.Text = text.Format(TextKey.SaveError, error.Message); return false; }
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
                string notice = item.Minutes == 0 ? text[TextKey.StartTime] : text.Format(TextKey.MinutesBefore, item.Minutes);
                string timeLabel = item.At.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);
                var row = new ListViewItem(new[] { "", text.ScheduleLabel(item), timeLabel, item.Title, notice });
                row.Tag = item;
                row.Checked = item.Notify;
                list.Items.Add(row);
                if (selected != null && selected.Id == item.Id) row.Selected = true;
            }
            list.EndUpdate();
            FitColumns();
            refreshingList = false;
            edit.Enabled = remove.Enabled = list.SelectedItems.Count > 0;
            status.Text = text[items.Count == 0 ? TextKey.NoReminders : TextKey.ListHint];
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
            var popup = new Toast(text.ReminderMessage(item.Title, start, now), text.StartDetail(start, now), text[TextKey.Close], RestoreWindow);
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
    }
}
