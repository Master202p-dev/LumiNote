using System;

namespace LumiNote
{
    public static class Loc
    {
        private static string _lang = "ru";

        public static string CurrentLang
        {
            get { return _lang; }
        }

        public static bool IsEnglish
        {
            get { return string.Equals(_lang, "en", StringComparison.OrdinalIgnoreCase); }
        }

        public static void SetLang(string lang)
        {
            if (string.Equals(lang, "en", StringComparison.OrdinalIgnoreCase))
                _lang = "en";
            else
                _lang = "ru";
        }

        public static string T(string ru, string en)
        {
            return IsEnglish ? en : ru;
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes < 1024)
                return bytes + " " + T("Б", "B");
            if (bytes < 1024 * 1024)
                return string.Format("{0:0.#} {1}", bytes / 1024.0, T("КБ", "KB"));
            return string.Format("{0:0.##} {1}", bytes / (1024.0 * 1024.0), T("МБ", "MB"));
        }

        public static string RepeatLabel(string repeat)
        {
            if (repeat == "daily") return T("Ежедневно", "Daily");
            if (repeat == "weekdays") return T("По будням", "Weekdays");
            if (repeat == "weekly") return T("Еженедельно", "Weekly");
            if (repeat == "monthly") return T("Ежемесячно", "Monthly");
            return T("Один раз", "Once");
        }

        public static string FolderDisplayName(string id, string rawName)
        {
            if (id == "all") return T("Все", "All");
            if (id == "personal") return rawName == "Личное" || rawName == "Personal" ? T("Личное", "Personal") : rawName;
            if (id == "work") return rawName == "Работа" || rawName == "Work" ? T("Работа", "Work") : rawName;
            if (id == "shopping") return rawName == "Покупки" || rawName == "Shopping" ? T("Покупки", "Shopping") : rawName;
            if (id == "ideas") return rawName == "Идеи" || rawName == "Ideas" ? T("Идеи", "Ideas") : rawName;
            if (id == "hidden") return T("Скрытые", "Hidden");
            if (id == "trash") return T("Корзина", "Trash");
            return rawName;
        }

        public static string FormatRelativeDate(DateTime utc)
        {
            DateTime local = utc.ToLocalTime();
            DateTime now = DateTime.Now;
            TimeSpan diff = now - local;

            if (diff.TotalSeconds >= -60 && diff.TotalMinutes < 1)
                return T("только что", "just now");
            if (diff.TotalMinutes >= 1 && diff.TotalHours < 1)
                return string.Format("{0} {1}", (int)diff.TotalMinutes, T("мин назад", "min ago"));
            if (local.Date == now.Date)
                return T("Сегодня, ", "Today, ") + local.ToString("HH:mm");
            if (local.Date == now.Date.AddDays(-1))
                return T("Вчера, ", "Yesterday, ") + local.ToString("HH:mm");
            if (local.Year == now.Year)
                return IsEnglish
                    ? local.ToString("MMM d, HH:mm", System.Globalization.CultureInfo.InvariantCulture)
                    : local.ToString("dd.MM, HH:mm", System.Globalization.CultureInfo.InvariantCulture);
            return local.ToString("dd.MM.yyyy", System.Globalization.CultureInfo.InvariantCulture);
        }

        public static string FormatReminder(DateTime local)
        {
            DateTime now = DateTime.Now;
            if (local.Date == now.Date)
                return T("Сегодня в ", "Today at ") + local.ToString("HH:mm");
            if (local.Date == now.Date.AddDays(1))
                return T("Завтра в ", "Tomorrow at ") + local.ToString("HH:mm");
            if (local.Year == now.Year)
                return IsEnglish
                    ? local.ToString("MMM d, HH:mm", System.Globalization.CultureInfo.InvariantCulture)
                    : local.ToString("dd.MM в HH:mm", System.Globalization.CultureInfo.InvariantCulture);
            return local.ToString("dd.MM.yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
