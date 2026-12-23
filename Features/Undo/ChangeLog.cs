using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace WinVora
{
    internal enum ChangeKind { Setting, StartupToggle, StartupRemoved }

    // Eine Änderung, die WinVora selbst vorgenommen hat und zurücknehmen kann.
    internal sealed class ChangeRecord
    {
        public DateTime TimestampUtc { get; set; }
        public ChangeKind Kind { get; set; }
        // Name der Einstellung oder Kennung des Autostart-Eintrags in seiner Quelle.
        public string Target { get; set; } = "";
        public StartupSource Source { get; set; }
        public string Name { get; set; } = "";
        // Einstellungen als JSON, Autostart als True/False, bei entfernten Einträgen
        // der ursprüngliche Befehl.
        public string OldValue { get; set; } = "";
        public string NewValue { get; set; } = "";
        public bool WasEnabled { get; set; }
        public bool ExpandCommand { get; set; }
        public DateTime? UndoneUtc { get; set; }
    }

    // Liegt in einer eigenen Datei, damit auch ein Zurücksetzen aller Einstellungen
    // zurückgenommen werden kann.
    internal sealed class ChangeLog
    {
        internal const int MaxRecords = 100;
        // Mehrmaliges Umschalten kurz hintereinander zählt als eine Änderung.
        internal static readonly TimeSpan MergeWindow = TimeSpan.FromMinutes(5);

        private readonly object _sync = new();
        private readonly string _path;
        private readonly List<ChangeRecord> _records;

        private ChangeLog(string path, List<ChangeRecord> records)
        {
            _path = path;
            _records = records;
        }

        public static ChangeLog Load(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    var records = JsonSerializer.Deserialize<List<ChangeRecord?>>(File.ReadAllText(path)) ?? new();
                    return new ChangeLog(path, records.OfType<ChangeRecord>()
                        .Where(record => !string.IsNullOrWhiteSpace(record.Target)).Take(MaxRecords).ToList());
                }
            }
            catch (Exception ex) { Logger.LogError("Änderungsliste lesen", ex); }
            return new ChangeLog(path, new());
        }

        // Neueste zuerst.
        public IReadOnlyList<ChangeRecord> Records
        {
            get { lock (_sync) return _records.ToList(); }
        }

        public void Add(ChangeRecord record)
        {
            lock (_sync)
            {
                ChangeRecord? latest = _records.FirstOrDefault(existing =>
                    existing.Kind == record.Kind && existing.Source == record.Source &&
                    existing.Target.Equals(record.Target, StringComparison.OrdinalIgnoreCase));
                bool merge = record.Kind != ChangeKind.StartupRemoved && latest is { UndoneUtc: null } &&
                    latest.NewValue == record.OldValue &&
                    record.TimestampUtc - latest.TimestampUtc <= MergeWindow;
                if (merge)
                {
                    _records.Remove(latest!);
                    record.OldValue = latest!.OldValue;
                }
                if (record.OldValue != record.NewValue) _records.Insert(0, record);
                if (_records.Count > MaxRecords) _records.RemoveRange(MaxRecords, _records.Count - MaxRecords);
                Save();
            }
        }

        public void MarkUndone(ChangeRecord record, DateTime nowUtc)
        {
            lock (_sync)
            {
                record.UndoneUtc = nowUtc;
                Save();
            }
        }

        private void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
                string temporary = _path + ".tmp";
                File.WriteAllText(temporary, JsonSerializer.Serialize(_records));
                File.Move(temporary, _path, overwrite: true);
            }
            catch (Exception ex) { Logger.LogError("Änderungsliste speichern", ex); }
        }
    }
}
