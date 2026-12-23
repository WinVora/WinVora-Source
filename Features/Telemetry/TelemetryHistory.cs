using System;
using System.Collections.Generic;

namespace WinVora
{
    internal enum TelemetryMetric { Cpu, Ram, Gpu, CpuTemperature, GpuTemperature }

    internal readonly record struct TelemetryPoint(double X, double Value);

    internal sealed record TelemetrySeries(
        IReadOnlyList<IReadOnlyList<TelemetryPoint>> Segments,
        double? Current, double? Minimum, double? Average, double? Maximum);

    // Ringpuffer mit fester Größe: eine Stunde bei einem Messwert pro Sekunde.
    // Er speichert nur mit, was für die Live-Anzeige ohnehin gemessen wird.
    internal sealed class TelemetryHistory
    {
        public const int DefaultCapacity = 3600;
        private const int MetricCount = 5;
        private const int MaxPoints = 240;
        // Längere Pausen (andere Seite, Infobereich, Standby) bleiben Lücken.
        internal const long MaxGapMilliseconds = 20_000;

        public static TelemetryHistory Shared { get; } = new(DefaultCapacity);

        private readonly object _sync = new();
        private readonly long[] _times;
        private readonly float[] _values;
        private int _next;
        private int _count;

        public TelemetryHistory(int capacity)
        {
            _times = new long[capacity];
            _values = new float[capacity * MetricCount];
        }

        public int Count { get { lock (_sync) return _count; } }

        public void Record(long timeMilliseconds, double cpu, double ram, double? gpu, double? cpuTemperature, double? gpuTemperature)
        {
            lock (_sync)
            {
                _times[_next] = timeMilliseconds;
                int offset = _next * MetricCount;
                _values[offset] = ToStored(Math.Clamp(cpu, 0, 100));
                _values[offset + 1] = ToStored(Math.Clamp(ram, 0, 100));
                _values[offset + 2] = ToStored(gpu is { } load ? Math.Clamp(load, 0, 100) : null);
                _values[offset + 3] = ToStored(cpuTemperature);
                _values[offset + 4] = ToStored(gpuTemperature);
                _next = (_next + 1) % _times.Length;
                if (_count < _times.Length) _count++;
            }
        }

        // X läuft von 0 (Beginn des Zeitraums) bis 1 (jetzt). Kennzahlen kommen aus
        // allen Messwerten, nur die gezeichnete Linie wird zusammengefasst.
        public TelemetrySeries GetSeries(TelemetryMetric metric, long nowMilliseconds, TimeSpan range)
        {
            var segments = new List<IReadOnlyList<TelemetryPoint>>();
            var segment = new List<TelemetryPoint>();
            double? current = null, minimum = null, maximum = null;
            double sum = 0;
            int samples = 0;
            double length = range.TotalMilliseconds;
            long start = nowMilliseconds - (long)length;

            double bucketX = 0, bucketSum = 0;
            int bucketCount = 0;
            int bucket = -1;
            long previous = long.MinValue;

            void FlushBucket()
            {
                if (bucketCount > 0) segment.Add(new TelemetryPoint(bucketX / bucketCount, bucketSum / bucketCount));
                bucketX = bucketSum = 0;
                bucketCount = 0;
            }
            void FlushSegment()
            {
                FlushBucket();
                bucket = -1;
                if (segment.Count > 0) segments.Add(segment);
                segment = new List<TelemetryPoint>();
            }

            lock (_sync)
            {
                for (int index = 0; index < _count; index++)
                {
                    int slot = (_next - _count + index + _times.Length) % _times.Length;
                    long time = _times[slot];
                    if (time < start || time > nowMilliseconds) continue;
                    float value = _values[slot * MetricCount + (int)metric];
                    if (float.IsNaN(value)) continue;

                    if (previous != long.MinValue && time - previous > MaxGapMilliseconds) FlushSegment();
                    previous = time;
                    double x = (time - start) / length;
                    int target = Math.Min(MaxPoints - 1, (int)(x * MaxPoints));
                    if (target != bucket)
                    {
                        FlushBucket();
                        bucket = target;
                    }
                    bucketX += x;
                    bucketSum += value;
                    bucketCount++;

                    current = value;
                    minimum = minimum is { } low ? Math.Min(low, value) : value;
                    maximum = maximum is { } high ? Math.Max(high, value) : value;
                    sum += value;
                    samples++;
                }
            }
            FlushSegment();
            // Ein alter Messwert ist kein aktueller Wert.
            if (previous == long.MinValue || nowMilliseconds - previous > MaxGapMilliseconds) current = null;
            return new TelemetrySeries(segments, current, minimum, samples > 0 ? sum / samples : null, maximum);
        }

        // Feste, beschriftete Stufen statt einer Achse, die jede kleine
        // Schwankung auf die volle Höhe streckt.
        public static double GetLoadScale(double? maximum) => maximum switch
        {
            null or <= 20 => 25,
            <= 45 => 50,
            _ => 100
        };

        private static float ToStored(double? value) =>
            value is { } number && double.IsFinite(number) ? (float)number : float.NaN;
    }
}
