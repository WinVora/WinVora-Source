using System;

namespace WinVora
{
    // Legt fest, wo WinVora nach eigenen Updates sucht und welchen Adressen es
    // beim Download vertraut.
    internal static class UpdateFeed
    {
#if WINVORA_UPDATE_TEST
        // Nur in der Testfassung von scripts\Test-SelfUpdate.ps1. Erlaubt ist
        // ausschließlich der eigene PC, damit der Ablauf ohne Release testbar ist.
        private static readonly Uri TestBase = ReadTestBase();
        public static string LatestReleaseUrl => new Uri(TestBase, "latest").AbsoluteUri;
        public static string AllReleasesUrl => new Uri(TestBase, "releases").AbsoluteUri;
        public static bool IsTrustedSource(Uri uri) => uri.IsLoopback && uri.Port == TestBase.Port;
        public static bool IsTrustedTarget(Uri? uri) => uri != null && IsTrustedSource(uri);

        private static Uri ReadTestBase()
        {
            string? value = Environment.GetEnvironmentVariable("WINVORA_UPDATE_TEST_FEED");
            return Uri.TryCreate(value, UriKind.Absolute, out Uri? uri) && uri.IsLoopback
                ? uri
                : throw new InvalidOperationException("WINVORA_UPDATE_TEST_FEED muss auf den eigenen PC zeigen.");
        }
#else
        // Öffentliches Downloads-Repo, nicht das Quellcode-Repo.
        private const string ReleasesApi = "https://api.github.com/repos/WinVora/WinVora-Releases/releases";
        public static string LatestReleaseUrl => ReleasesApi + "/latest";
        public static string AllReleasesUrl => ReleasesApi + "?per_page=20";

        public static bool IsTrustedSource(Uri uri) =>
            uri.Scheme == Uri.UriSchemeHttps &&
            uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase);

        // GitHub leitet Downloads auf seinen eigenen Dateiserver um.
        public static bool IsTrustedTarget(Uri? uri) =>
            uri != null && uri.Scheme == Uri.UriSchemeHttps &&
            (uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase) ||
             uri.Host.EndsWith(".githubusercontent.com", StringComparison.OrdinalIgnoreCase));
#endif
    }
}
