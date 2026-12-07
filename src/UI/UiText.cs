using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Reminder.UI
{
    internal enum TextKey
    {
        Settings,
        SettingsMenu,
        Language,
        Title,
        Type,
        Once,
        Repeating,
        Weekdays,
        EveryDay,
        DateAndTime,
        StartTime,
        StartTimeStep,
        Notify,
        EnableNotification,
        LeadTimeHint,
        Add,
        SaveChanges,
        Clear,
        SavedReminders,
        Edit,
        Delete,
        TryNotification,
        Schedule,
        Time,
        NotificationTime,
        OpenApp,
        Exit,
        SampleMeeting,
        RunAtSignIn,
        StartupHint,
        StartupReadError,
        Save,
        Confirm,
        Cancel,
        Close,
        SettingsError,
        TitleRequired,
        DaysRequired,
        FutureRequired,
        TimeStepRequired,
        LeadStepRequired,
        Saved,
        NotificationsOn,
        NotificationsOff,
        ConfirmDelete,
        Deleted,
        SaveError,
        NoReminders,
        ListHint,
        MinutesBefore,
        DueSoon,
        DueNow,
        Started,
        StartDetail,
        AlreadyRunning,
        StartupError,
    }

    internal sealed class UiText
    {
        private static readonly string[] Codes = { "en", "ja", "zh-CN", "ko" };
        internal static readonly string[] LanguageNames = { "English", "日本語", "简体中文", "한국어" };
        private static readonly string[][] ShortDays = {
            new[] { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" },
            new[] { "日", "月", "火", "水", "木", "金", "土" },
            new[] { "日", "一", "二", "三", "四", "五", "六" },
            new[] { "일", "월", "화", "수", "목", "금", "토" }
        };

        // Each entry is ordered English, Japanese, Simplified Chinese, Korean.
        private static readonly Dictionary<TextKey, string[]> Strings = new Dictionary<TextKey, string[]> {
            { TextKey.Settings           , new[] { "Settings", "設定", "设置", "설정" } },
            { TextKey.SettingsMenu       , new[] { "Settings…", "設定…", "设置…", "설정…" } },
            { TextKey.Language           , new[] { "Language", "言語", "语言", "언어" } },
            { TextKey.Title              , new[] { "Title", "タイトル", "标题", "제목" } },
            { TextKey.Type               , new[] { "Type", "予定の種類", "日程类型", "일정 유형" } },
            { TextKey.Once               , new[] { "One-time", "単発", "单次", "한 번" } },
            { TextKey.Repeating          , new[] { "Repeating", "繰り返し", "重复", "반복" } },
            { TextKey.Weekdays           , new[] { "Days", "曜日", "星期", "요일" } },
            { TextKey.EveryDay           , new[] { "Every day", "毎日", "每天", "매일" } },
            { TextKey.DateAndTime        , new[] { "Date/time", "日時", "日期和时间", "날짜 및 시간" } },
            { TextKey.StartTime          , new[] { "Start time", "開始時刻", "开始时间", "시작 시각" } },
            { TextKey.StartTimeStep      , new[] { "Start time (5-minute steps)", "開始時刻（5分刻み）", "开始时间（每 5 分钟）", "시작 시각(5분 단위)" } },
            { TextKey.Notify             , new[] { "Notify", "通知", "通知", "알림" } },
            { TextKey.EnableNotification , new[] { "Notify me", "通知する", "启用通知", "알림 받기" } },
            { TextKey.LeadTimeHint       , new[] { "min before (0 = start)", "分前（0は開始時刻）", "分钟前（0 为开始时）", "분 전(0은 시작 시각)" } },
            { TextKey.Add                , new[] { "Add reminder", "予定を追加", "添加提醒", "알림 추가" } },
            { TextKey.SaveChanges        , new[] { "Save changes", "変更を保存", "保存更改", "변경 사항 저장" } },
            { TextKey.Clear              , new[] { "Clear", "入力をクリア", "清空输入", "입력 지우기" } },
            { TextKey.SavedReminders     , new[] { "Scheduled reminders", "登録した予定", "已保存的日程", "등록된 일정" } },
            { TextKey.Edit               , new[] { "Edit", "編集", "编辑", "편집" } },
            { TextKey.Delete             , new[] { "Delete", "削除", "删除", "삭제" } },
            { TextKey.TryNotification    , new[] { "Test notification", "通知を試す", "测试通知", "알림 테스트" } },
            { TextKey.Schedule           , new[] { "Schedule", "日程", "日程", "일정" } },
            { TextKey.Time               , new[] { "Time", "時間", "时间", "시간" } },
            { TextKey.NotificationTime   , new[] { "Alert time", "通知時刻", "通知时间", "알림 시각" } },
            { TextKey.OpenApp            , new[] { "Open {0}", "{0} を開く", "打开 {0}", "{0} 열기" } },
            { TextKey.Exit               , new[] { "Exit", "終了", "退出", "종료" } },
            { TextKey.SampleMeeting      , new[] { "Team meeting", "定例会議", "例行会议", "정기 회의" } },
            { TextKey.RunAtSignIn        , new[] { "Start when I sign in to Windows", "Windowsへのサインイン時に起動する", "登录 Windows 时启动", "Windows에 로그인할 때 시작" } },
            { TextKey.StartupHint        , new[] { "At sign-in, Reminder waits in the system tray.", "自動起動したときは、タスクトレイで通知を待機します。", "登录后，Reminder 在系统托盘中等待发送通知。", "로그인하면 Reminder가 시스템 트레이에서 알림을 기다립니다." } },
            { TextKey.StartupReadError   , new[] { "Could not read the startup setting for this account.", "このアカウントの自動起動設定を読み取れませんでした。", "无法读取此账户的启动设置。", "이 계정의 자동 시작 설정을 읽을 수 없습니다." } },
            { TextKey.Save               , new[] { "Save", "保存", "保存", "저장" } },
            { TextKey.Confirm            , new[] { "Confirm", "確定", "确定", "확인" } },
            { TextKey.Cancel             , new[] { "Cancel", "キャンセル", "取消", "취소" } },
            { TextKey.Close              , new[] { "Close", "閉じる", "关闭", "닫기" } },
            { TextKey.SettingsError      , new[] { "Could not save settings.\n{0}", "設定を保存できませんでした。\n{0}", "无法保存设置。\n{0}", "설정을 저장할 수 없습니다.\n{0}" } },
            { TextKey.TitleRequired      , new[] { "Enter a title.", "タイトルを入力してください。", "请输入标题。", "제목을 입력하세요." } },
            { TextKey.DaysRequired       , new[] { "Select Every day or at least one day.", "毎日、または曜日を1つ以上選んでください。", "请选择每天或至少选中一天。", "매일 또는 요일을 하나 이상 선택하세요." } },
            { TextKey.FutureRequired     , new[] { "Choose a future date and time.", "未来の日時を指定してください。", "请选择将来的日期和时间。", "미래의 날짜와 시간을 선택하세요." } },
            { TextKey.TimeStepRequired   , new[] { "Choose a start time in 5-minute steps.", "開始時刻は5分刻みで選んでください。", "请选择以 5 分钟为间隔的开始时间。", "시작 시각을 5분 단위로 선택하세요." } },
            { TextKey.LeadStepRequired   , new[] { "Enter the lead time in 5-minute steps.", "通知までの分数は5分刻みで入力してください。", "请以 5 分钟为单位输入提前通知的时长。", "알림 시점을 5분 단위로 입력하세요." } },
            { TextKey.Saved              , new[] { "Saved “{0}”.", "「{0}」を保存しました。", "已保存“{0}”。", "‘{0}’을(를) 저장했습니다." } },
            { TextKey.NotificationsOn    , new[] { "Notifications enabled for “{0}”.", "「{0}」の通知をオンにしました。", "已开启“{0}”的通知。", "‘{0}’의 알림을 켰습니다." } },
            { TextKey.NotificationsOff   , new[] { "Notifications disabled for “{0}”.", "「{0}」の通知をオフにしました。", "已关闭“{0}”的通知。", "‘{0}’의 알림을 껐습니다." } },
            { TextKey.ConfirmDelete      , new[] { "Delete “{0}”?", "「{0}」を削除しますか？", "确定删除“{0}”吗？", "‘{0}’을(를) 삭제하시겠습니까?" } },
            { TextKey.Deleted            , new[] { "Reminder deleted.", "予定を削除しました。", "已删除日程。", "일정을 삭제했습니다." } },
            { TextKey.SaveError          , new[] { "Could not save reminders. {0}", "保存できませんでした。 {0}", "无法保存日程。{0}", "일정을 저장할 수 없습니다. {0}" } },
            { TextKey.NoReminders        , new[] { "Scheduled reminders will appear here.", "登録した予定はここに表示されます。", "已保存的日程会在此显示。", "등록된 일정이 여기에 표시됩니다." } },
            { TextKey.ListHint           , new[] { "Use the checkboxes to turn notifications on or off.", "一覧のチェックで通知を切り替えられます。", "勾选或取消勾选可开关通知。", "체크박스로 알림을 켜거나 끌 수 있습니다." } },
            { TextKey.MinutesBefore      , new[] { "{0} min before", "{0}分前", "提前 {0} 分钟", "{0}분 전" } },
            { TextKey.DueSoon            , new[] { "{0} - Starts in {1} min", "{0} - {1}分前", "{0} - 还有 {1} 分钟开始", "{0} - 시작 {1}분 전입니다" } },
            { TextKey.DueNow             , new[] { "{0} - Starting now", "{0} - 開始時刻", "{0} - 现在开始", "{0} - 시작 시각입니다" } },
            { TextKey.Started            , new[] { "{0} - Start time has passed", "{0} - 開始時刻を過ぎました", "{0} - 已过开始时间", "{0} - 시작 시각이 지났습니다" } },
            { TextKey.StartDetail        , new[] { "Starts at {0}", "開始 {0}", "开始时间 {0}", "시작 {0}" } },
            { TextKey.AlreadyRunning     , new[] { "Reminder is already running. Open it from the system tray.", "起動済みです。タスクトレイのアイコンから開けます。", "Reminder 已在运行，可从系统托盘打开。", "Reminder가 이미 실행 중입니다. 시스템 트레이에서 열 수 있습니다." } },
            { TextKey.StartupError       , new[] { "Could not start Reminder.\n{0}", "起動できませんでした。\n{0}", "无法启动 Reminder。\n{0}", "Reminder를 시작할 수 없습니다.\n{0}" } },
        };

        private readonly CultureInfo culture;
        public int LanguageIndex { get; private set; }

        public UiText(string code)
        {
            LanguageIndex = Math.Max(0, Array.FindIndex(Codes, value => string.Equals(value, code, StringComparison.OrdinalIgnoreCase)));
            culture = CultureInfo.GetCultureInfo(Codes[LanguageIndex]);
        }

        public static string CodeAt(int index)
        {
            return Codes[index];
        }

        public string this[TextKey key] { get { return Strings[key][LanguageIndex]; } }

        public string Format(TextKey key, params object[] values)
        {
            return string.Format(culture, this[key], values);
        }

        public string ShortDay(int day)
        {
            return ShortDays[LanguageIndex][day];
        }

        public string FullDay(int day)
        {
            return culture.DateTimeFormat.GetDayName((DayOfWeek)day);
        }

        public string ScheduleLabel(Appointment appointment)
        {
            if (appointment.RepeatDays == 0) return appointment.At.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);
            if (appointment.RepeatDays == Appointment.AllDays) return this[TextKey.EveryDay];
            return string.Join("/", Enumerable.Range(0, ShortDays[LanguageIndex].Length)
                .Where(day => appointment.RunsOn((DayOfWeek)day)).Select(ShortDay));
        }

        public string ReminderMessage(string title, DateTime start, DateTime now)
        {
            if (now >= start.AddMinutes(1)) return Format(TextKey.Started, title);
            int remaining = (int)Math.Ceiling((start - now).TotalMinutes);
            return remaining > 0 ? Format(TextKey.DueSoon, title, remaining) : Format(TextKey.DueNow, title);
        }

        public string StartDetail(DateTime start, DateTime now)
        {
            string time = start.ToString("HH:mm", CultureInfo.InvariantCulture);
            string detail = start.Date == now.Date ? time
                : start.ToString("MM/dd", CultureInfo.InvariantCulture) + " (" + ShortDay((int)start.DayOfWeek) + ") " + time;
            return Format(TextKey.StartDetail, detail);
        }
    }
}
