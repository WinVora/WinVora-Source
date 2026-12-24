using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace WinVora
{
    internal sealed record TransferProgram(string Id, string Name, string Source);

    internal sealed record ManualProgram(string Name, string Version, string Publisher);

    internal sealed record PcTransferData(
        DateTime CreatedUtc,
        IReadOnlyList<TransferProgram> Programs,
        IReadOnlyList<ManualProgram> ManualPrograms,
        JsonObject? Settings,
        int RejectedPrograms = 0);

    // Liest und schreibt die Umzugsdatei. Beim Einlesen gilt die Datei als fremd:
    // Alles, was nicht genau passt, wird abgelehnt oder übersprungen.
    internal static class PcTransferFile
    {
        public const string Format = "winvora-pc-transfer";
        public const int Version = 1;
        public const int MaxFileBytes = 2 * 1024 * 1024;
        private const int MaxPrograms = 2000;
        private const int MaxTextLength = 200;

        private static readonly Regex WingetId = new(
            @"\A[A-Za-z0-9][A-Za-z0-9+_-]{0,63}(\.[A-Za-z0-9+_-]{1,64}){1,7}\z", RegexOptions.CultureInvariant);
        private static readonly Regex StoreId = new(@"\A[A-Z0-9]{12,16}\z", RegexOptions.CultureInvariant);

        // Bewusst ohne Autostart, Automatik, Updatekanal, Löschbestätigungen,
        // Adminfreigaben, Ordner und Fensterpositionen: Diese Werte hängen am
        // PC oder dürfen nicht durch eine Datei verändert werden.
        internal static readonly string[] TransferableSettings =
        {
            nameof(AppSettings.GlassIntensity), nameof(AppSettings.UseMica), nameof(AppSettings.AnimationMode),
            nameof(AppSettings.ColorScheme), nameof(AppSettings.Language), nameof(AppSettings.StartupPage),
            nameof(AppSettings.LiveUpdateIntervalSeconds), nameof(AppSettings.StorageGrowthWarningBytes),
            nameof(AppSettings.HiddenDashboardCards), nameof(AppSettings.DashboardCardOrder), nameof(AppSettings.GreetWithName),
            nameof(AppSettings.NotifyUpdateCompletion), nameof(AppSettings.NotifyRestartRequired),
            nameof(AppSettings.OfferUninstallLeftoverScan), nameof(AppSettings.OfferRestorePoint)
        };

        public static bool IsValidPackage(string? id, string? source) => source switch
        {
            "winget" => id != null && WingetId.IsMatch(id),
            "msstore" => id != null && StoreId.IsMatch(id),
            _ => false
        };

        public static string Write(PcTransferData data)
        {
            var programs = new JsonArray();
            foreach (var program in data.Programs)
                programs.Add(new JsonObject { ["id"] = program.Id, ["name"] = program.Name, ["source"] = program.Source });
            var manual = new JsonArray();
            foreach (var program in data.ManualPrograms)
                manual.Add(new JsonObject { ["name"] = program.Name, ["version"] = program.Version, ["publisher"] = program.Publisher });
            var root = new JsonObject
            {
                ["format"] = Format,
                ["version"] = Version,
                ["createdUtc"] = data.CreatedUtc.ToString("O"),
                ["programs"] = programs,
                ["manualPrograms"] = manual
            };
            if (data.Settings != null) root["settings"] = data.Settings.DeepClone();
            return root.ToJsonString(new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            });
        }

        public static PcTransferData Load(string path)
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (stream.Length > MaxFileBytes) throw new InvalidDataException("Umzugsdatei ist zu groß.");
            // Die Datei könnte während des Lesens wachsen, deshalb zählt die Grenze auch hier.
            byte[] buffer = new byte[MaxFileBytes + 1];
            int length = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
            if (length > MaxFileBytes) throw new InvalidDataException("Umzugsdatei ist zu groß.");
            ReadOnlyMemory<byte> content = buffer.AsMemory(0, length);
            if (content.Span.StartsWith("\uFEFF"u8)) content = content[3..];
            return Parse(content);
        }

        public static PcTransferData Parse(ReadOnlyMemory<byte> json)
        {
            try
            {
                using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 8 });
                JsonElement root = document.RootElement;
                if (root.ValueKind != JsonValueKind.Object ||
                    Text(root, "format") != Format ||
                    !root.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.Number ||
                    !version.TryGetInt32(out int number) || number != Version)
                    throw new InvalidDataException("Keine Umzugsdatei von WinVora.");

                int rejected = 0;
                var programs = new List<TransferProgram>();
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (JsonElement item in Items(root, "programs"))
                {
                    string? id = Text(item, "id"), source = Text(item, "source");
                    if (!IsValidPackage(id, source)) { rejected++; continue; }
                    if (!seen.Add(id!)) continue;
                    string name = Clean(Text(item, "name"));
                    programs.Add(new TransferProgram(id!, name.Length == 0 ? id! : name, source!));
                }

                var manual = Items(root, "manualPrograms")
                    .Select(item => new ManualProgram(Clean(Text(item, "name")), Clean(Text(item, "version")), Clean(Text(item, "publisher"))))
                    .Where(program => program.Name.Length > 0).ToList();

                JsonObject? settings = null;
                if (root.TryGetProperty("settings", out var settingsElement))
                {
                    if (settingsElement.ValueKind != JsonValueKind.Object)
                        throw new InvalidDataException("Einstellungen in der Umzugsdatei sind ungültig.");
                    settings = new JsonObject();
                    foreach (var property in settingsElement.EnumerateObject())
                        if (TransferableSettings.Contains(property.Name, StringComparer.Ordinal))
                            settings[property.Name] = JsonNode.Parse(property.Value.GetRawText());
                    // Ungültige Werte sollen schon jetzt auffallen, nicht erst nach der Auswahl.
                    ApplySettings(new AppSettings(), settings);
                }

                DateTime created = root.TryGetProperty("createdUtc", out var date) && date.ValueKind == JsonValueKind.String &&
                                   date.TryGetDateTime(out DateTime value) ? value.ToUniversalTime() : DateTime.MinValue;
                return new PcTransferData(created, programs, manual, settings, rejected);
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException or ArgumentException)
            {
                throw new InvalidDataException("Umzugsdatei ist beschädigt.", ex);
            }
        }

        public static JsonObject ExportSettings(AppSettings settings)
        {
            var result = new JsonObject();
            foreach (PropertyInfo property in TransferableProperties())
                result[property.Name] = JsonSerializer.SerializeToNode(property.GetValue(settings), property.PropertyType);
            return result;
        }

        // Ändert nur die freigegebenen Werte, alles andere bleibt wie auf diesem PC.
        public static void ApplySettings(AppSettings target, JsonObject values)
        {
            try
            {
                var changes = TransferableProperties()
                    .Where(property => values[property.Name] != null)
                    .Select(property => (property, value: values[property.Name].Deserialize(property.PropertyType)))
                    .ToList();
                foreach (var (property, value) in changes) property.SetValue(target, value);
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException or NotSupportedException)
            {
                throw new InvalidDataException("Einstellungen in der Umzugsdatei sind ungültig.", ex);
            }
            string[] cards = new AppSettings().DashboardCardOrder.ToArray();
            target.DashboardCardOrder = KnownCards(target.DashboardCardOrder);
            target.HiddenDashboardCards = KnownCards(target.HiddenDashboardCards);
            target.Validate();

            List<string> KnownCards(List<string>? items) => (items ?? new())
                .Where(item => cards.Contains(item, StringComparer.Ordinal)).Distinct(StringComparer.Ordinal).ToList();
        }

        private static IEnumerable<PropertyInfo> TransferableProperties() =>
            TransferableSettings.Select(name => typeof(AppSettings).GetProperty(name)!);

        private static IEnumerable<JsonElement> Items(JsonElement root, string name)
        {
            if (!root.TryGetProperty(name, out var array)) return Array.Empty<JsonElement>();
            if (array.ValueKind != JsonValueKind.Array || array.GetArrayLength() > MaxPrograms)
                throw new InvalidDataException("Programmliste in der Umzugsdatei ist ungültig.");
            return array.EnumerateArray().ToList();
        }

        private static string? Text(JsonElement element, string name) =>
            element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) &&
            value.ValueKind == JsonValueKind.String ? value.GetString() : null;

        private static string Clean(string? value)
        {
            // Steuer- und Richtungszeichen könnten einen anderen Namen vortäuschen.
            string text = new((value ?? "").Where(character => !char.IsControl(character) &&
                char.GetUnicodeCategory(character) != System.Globalization.UnicodeCategory.Format).ToArray());
            text = text.Trim();
            return text.Length > MaxTextLength ? text[..MaxTextLength] : text;
        }
    }
}
