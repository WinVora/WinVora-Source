using System;

namespace WinVora
{
    internal static class ChangelogUiBuilder
    {
        public static string CategoryFor(string item, bool english)
        {
            string value = item.ToLowerInvariant();
            if (value.StartsWith("bugfix") || value.StartsWith("bug fix") || value.Contains("fixed") || value.Contains("behoben") || value.Contains("fehler"))
                return Localization.In(english, "Changelog.BugFixes");
            if (value.StartsWith("sicherheit") || value.StartsWith("safety") || value.Contains("warn") || value.Contains("neustart") || value.Contains("administrator"))
                return Localization.In(english, "Changelog.Safety");
            if (value.StartsWith("oberfläche") || value.StartsWith("interface") || value.Contains("design") || value.Contains("sidebar") || value.Contains("fenster"))
                return Localization.In(english, "Changelog.Interface");
            return Localization.In(english, "Changelog.Improvements");
        }

        public static string RemoveCategoryPrefix(string item)
        {
            int separator = item.IndexOf(':');
            return separator is > 0 and < 20 ? item[(separator + 1)..].Trim() : item;
        }
    }
}
