namespace WinVora
{
    internal static class UpdateUiBuilder
    {
        // Eine lesbare Zeile je Update: Versionssprung, Größe, Herausgeber und
        // was beim Installieren zu erwarten ist. Ohne Größe laufen die Details noch.
        public static string Summary(WingetPackage package, string? size, string? publisher, string hint)
        {
            static bool Known(string? value) => !string.IsNullOrWhiteSpace(value) && value is not ("Unbekannt" or "Unknown" or "N/A");
            var parts = new System.Collections.Generic.List<string> { $"{package.Version} → {package.Available}" };
            if (size == null) parts.Add(Localization.T("Winget.DetailsLoading"));
            else parts.Add(Known(size) ? size : Localization.T("Winget.SizeUnknown"));
            if (Known(publisher)) parts.Add(publisher!);
            if (hint.Length > 0) parts.Add(hint);
            return string.Join("  ·  ", parts);
        }

        public static string TechnicalDetails(WingetPackage package, bool english) =>
            (english ? "Install source: " : "Installationsquelle: ") + package.Source + "\n" +
            (english ? "Publisher: " : "Herausgeber: ") + package.Publisher + "\n" +
            (english ? "Download size: " : "Downloadgröße: ") + package.DownloadSize + "\n" +
            (english ? "Version change: " : "Versionsänderung: ") + package.Version + " → " + package.Available + "\n" +
            (english ? "Change notes: WinGet does not provide release notes for this package." : "Änderungsinformationen: WinGet stellt für dieses Paket keine Versionshinweise bereit.") + "\n\n" +
            (english ? "Package ID: " : "Paket-ID: ") + package.Id;
    }
}
