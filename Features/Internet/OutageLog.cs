using System;
using System.Collections.Generic;
using System.Linq;

namespace WinVora
{
    internal enum OutageCause { Internet, Local }

    internal sealed class Outage
    {
        public DateTime StartUtc { get; set; }
        public DateTime? EndUtc { get; set; }
        public OutageCause Cause { get; set; }
    }

    internal sealed class OutageData
    {
        public DateTime? SinceUtc { get; set; }
        public double WatchedSeconds { get; set; }
        public List<Outage> Items { get; set; } = new();
    }

    // Verlauf der Aussetzer. Ein einzelner verlorener Test zählt nicht, erst zwei nacheinander.
    internal sealed class OutageLog
    {
        internal const int KeepDays = 30;
        // Nach Standby ist offen, was dazwischen war. Diese Zeit zählt weder als Ausfall noch als beobachtet.
        internal static readonly TimeSpan LongestGap = TimeSpan.FromSeconds(90);

        private readonly object _sync = new();
        private readonly string? _path;
        private readonly OutageData _data;
        private DateTime? _last;
        private DateTime? _firstFailure;
        private Outage? _open;

        public OutageLog(string? path)
        {
            _path = path;
            _data = path == null ? new() : JsonFile.Load<OutageData>(path);
            _data.Items ??= new();
            // Wurde WinVora während eines Ausfalls beendet, ist dessen Ende unbekannt.
            _data.Items.RemoveAll(item => item == null || item.EndUtc == null);
        }

        // Nach dem ersten Fehlschlag wird schneller nachgesehen.
        public bool Suspicious { get { lock (_sync) return _firstFailure != null; } }

        public Outage? Current { get { lock (_sync) return _open; } }

        public DateTime? SinceUtc { get { lock (_sync) return _data.SinceUtc; } }

        public TimeSpan Watched { get { lock (_sync) return TimeSpan.FromSeconds(_data.WatchedSeconds); } }

        public IReadOnlyList<Outage> Items { get { lock (_sync) return _data.Items.OrderByDescending(item => item.StartUtc).ToList(); } }

        // Liefert true, wenn ein Ausfall beginnt oder endet.
        public bool Report(DateTime nowUtc, bool online, OutageCause cause)
        {
            lock (_sync)
            {
                if (_last is { } last && (nowUtc < last || nowUtc - last > LongestGap)) EndAt(last);
                else if (_last is { } before) _data.WatchedSeconds += (nowUtc - before).TotalSeconds;
                _last = nowUtc;
                _data.SinceUtc ??= nowUtc;
                if (online)
                {
                    _firstFailure = null;
                    if (_open == null) return false;
                    EndAt(nowUtc);
                    return true;
                }
                if (_firstFailure is not { } start)
                {
                    _firstFailure = nowUtc;
                    return false;
                }
                if (_open != null) return false;
                _open = new Outage { StartUtc = start, Cause = cause };
                _data.Items.Add(_open);
                _data.Items.RemoveAll(item => item.StartUtc < nowUtc.AddDays(-KeepDays));
                return true;
            }
        }

        private void EndAt(DateTime time)
        {
            if (_open != null) _open.EndUtc = time;
            _open = null;
            _firstFailure = null;
        }

        public void Pause()
        {
            lock (_sync)
            {
                if (_last is { } last) EndAt(last);
                _last = null;
            }
        }

        public void Clear()
        {
            lock (_sync)
            {
                _data.Items.Clear();
                _data.SinceUtc = null;
                _data.WatchedSeconds = 0;
                _open = null;
                _firstFailure = null;
                _last = null;
            }
            Save();
        }

        public void Save()
        {
            if (_path == null) return;
            lock (_sync) JsonFile.Save(_path, _data);
        }
    }
}
