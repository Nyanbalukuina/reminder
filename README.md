<img src="src/Assets/Reminder.png" width="96" height="96" alt="Reminder app icon">

# Reminder

**English** | [日本語](README.ja.md)

Reminder is a Windows desktop app that displays alerts for your scheduled tasks in the bottom-right corner of the screen. Schedule a one-time task or repeat it every day or on selected weekdays.

![Reminder notification card for a team meeting starting in 10 minutes](docs/images/notification-en.png)

The card shows the task and its start time and stays visible until you close it with **×**. If another alert arrives, it appears after you close the current card.

## Get started

1. Open `Reminder.exe`.
2. Enter a title and select **One-time** or **Repeating**. For a one-time reminder, choose a date and start time. For a repeating reminder, choose **Every day** or one or more weekdays, then set a start time.
3. Check **Notify me** and enter how many minutes before the start you want the alert. Start times and lead times use 5-minute increments. Set the lead time to **0** to get the alert at the start time.
4. Select **Add reminder**. Select **Test notification** to preview an alert.

![Reminder window with the schedule editor and a list of saved reminders](docs/images/window-en.png)

Use the checkbox on each row to turn its alerts on or off. For a repeating reminder, the checkbox applies to every occurrence. The list shows a date for one-time reminders and **Every day** or the selected weekdays for repeating reminders. Previously saved start times and lead times outside the 5-minute increments are preserved.

## System tray and settings

- Click **×** on the main window to keep Reminder running in the system tray. Double-click the tray icon to reopen the window, or right-click it and select **Exit** to quit. Alerts require Reminder to be running while you are signed in to Windows.
- Open **Settings…** from the main window or the tray menu. The app starts in English by default. Under **Language**, choose English, Japanese, Simplified Chinese, or Korean, then select **Save**.
- Enable **Start when I sign in to Windows** to have Reminder start in the tray at sign-in. This option is off by default. If you move or replace the executable, open the new copy and save your settings again to update the startup path.

## Notification timing and storage

Reminder checks for alerts every five minutes on the clock, such as 10:00, 10:05, and 10:10. It also checks at startup, when Windows wakes from sleep, and when the system time changes. If a check runs after an alert was due, Reminder can still show it up to two minutes after the scheduled start and displays the time remaining at the check. For repeating reminders with multiple eligible occurrences, it shows the most recent one.

Reminders are stored locally in `%LOCALAPPDATA%\Reminder\appointments.xml`.

## Build and distribution

Reminder uses Windows Forms and targets .NET Framework 4.8. See the [development guide](docs/development.md) for setup, build, and debugging, and the [distribution guide](docs/distribution.md) for packaging a ZIP. Both guides are in Japanese.
