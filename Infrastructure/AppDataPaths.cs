using System;
using System.IO;

namespace WinVora
{
    // Gemeinsamer Ordner für Einstellungen, Protokoll und Zwischenstände.
    internal static class AppDataPaths
    {
        public static string Root { get; private set; } = ResolveRoot();

        // Automatische Tests dürfen weder das echte Protokoll noch echte Einstellungen anfassen.
        internal static void UseTestRoot(string directory) => Root = directory;

        public static string File(string name) => Path.Combine(Root, name);

        private static string ResolveRoot()
        {
#if WINVORA_UPDATE_TEST
            // Die Testfassung darf die echten Einstellungen nie berühren und
            // startet deshalb ohne eigenen Datenordner gar nicht erst.
            return Environment.GetEnvironmentVariable("WINVORA_UPDATE_TEST_DATA")
                ?? throw new InvalidOperationException("WINVORA_UPDATE_TEST_DATA fehlt.");
#else
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinVora");
#endif
        }
    }
}
