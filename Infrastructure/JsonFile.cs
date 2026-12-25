using System;
using System.IO;
using System.Text.Json;

namespace WinVora
{
    // Kleine Messwertdateien im Datenordner. Eine beschädigte Datei beginnt von vorn,
    // und beim Schreiben bleibt die alte Fassung bis zuletzt erhalten.
    internal static class JsonFile
    {
        public static T Load<T>(string path) where T : new()
        {
            try
            {
                if (File.Exists(path)) return JsonSerializer.Deserialize<T>(File.ReadAllText(path)) ?? new T();
            }
            catch (Exception ex) { Logger.LogError($"{Path.GetFileName(path)} lesen", ex); }
            return new T();
        }

        public static void Save<T>(string path, T value)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                string temporary = path + ".tmp";
                File.WriteAllText(temporary, JsonSerializer.Serialize(value));
                File.Move(temporary, path, overwrite: true);
            }
            catch (Exception ex) { Logger.LogErrorOnce($"{Path.GetFileName(path)} speichern", ex); }
        }
    }
}
