using System;
using System.Buffers.Binary;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WinVora.Tests
{
    [TestClass]
    public sealed class MonitoringTests
    {
        private static DriveHealth Drive(int? windows = 0) => new(0, "Testlaufwerk", "NVMe SSD", 1000, windows);

        private static byte[] NvmeLog(byte warnings, ushort kelvin, byte spare, byte threshold, byte used, ulong hours)
        {
            var log = new byte[512];
            log[0] = warnings;
            BinaryPrimitives.WriteUInt16LittleEndian(log.AsSpan(1), kelvin);
            log[3] = spare;
            log[4] = threshold;
            log[5] = used;
            BinaryPrimitives.WriteUInt64LittleEndian(log.AsSpan(128), hours);
            return log;
        }

        [TestMethod]
        public void NvmeLogIsDecoded()
        {
            DriveHealth drive = DriveHealthEvaluator.ApplyNvmeLog(Drive(), NvmeLog(0, 314, 100, 10, 4, 2898));
            Assert.AreEqual(41d, drive.Temperature);
            Assert.AreEqual(96d, drive.RemainingLife);
            Assert.AreEqual(4d, drive.UsedPercent);
            Assert.AreEqual(2898d, drive.PowerOnHours);
            Assert.AreEqual((DriveHealthState.Healthy, DriveIssue.None), DriveHealthEvaluator.Evaluate(drive));
        }

        [TestMethod]
        public void EmptyOrShortNvmeLogGivesNoValues()
        {
            foreach (byte[] log in new[] { new byte[512], Enumerable.Repeat((byte)0xFF, 512).ToArray(), new byte[20] })
                Assert.AreEqual(Drive(null), DriveHealthEvaluator.ApplyNvmeLog(Drive(null), log));
        }

        [TestMethod]
        public void UsedPercentAboveHundredMeansNoRemainingLife()
        {
            DriveHealth drive = DriveHealthEvaluator.ApplyNvmeLog(Drive(), NvmeLog(0, 300, 100, 10, 130, 1));
            Assert.AreEqual(0d, drive.RemainingLife);
            Assert.AreEqual(DriveIssue.Worn, DriveHealthEvaluator.Evaluate(drive).Issue);
        }

        [TestMethod]
        public void OnlyClearSignalsCauseWarnings()
        {
            Assert.AreEqual(DriveHealthState.Unknown, DriveHealthEvaluator.Evaluate(Drive(null)).State);
            Assert.AreEqual(DriveHealthState.Healthy, DriveHealthEvaluator.Evaluate(Drive() with { Temperature = 69 }).State);
            Assert.AreEqual(DriveIssue.Hot, DriveHealthEvaluator.Evaluate(Drive() with { Temperature = 70 }).Issue);
            Assert.AreEqual(DriveHealthState.Healthy, DriveHealthEvaluator.Evaluate(Drive() with { UsedPercent = 89 }).State);
            Assert.AreEqual(DriveIssue.Worn, DriveHealthEvaluator.Evaluate(Drive() with { UsedPercent = 90 }).Issue);
            Assert.AreEqual((DriveHealthState.Warning, DriveIssue.WindowsWarning), DriveHealthEvaluator.Evaluate(Drive(1)));
            Assert.AreEqual((DriveHealthState.Critical, DriveIssue.FailurePredicted), DriveHealthEvaluator.Evaluate(Drive(2)));
            Assert.AreEqual(DriveIssue.FailurePredicted, DriveHealthEvaluator.Evaluate(Drive() with { NvmeWarnings = 0x04 }).Issue);
            Assert.AreEqual(DriveIssue.ReadOnly, DriveHealthEvaluator.Evaluate(Drive() with { NvmeWarnings = 0x08 }).Issue);
            Assert.AreEqual(DriveIssue.SpareLow, DriveHealthEvaluator.Evaluate(Drive() with { SparePercent = 9, SpareThreshold = 10 }).Issue);
            Assert.AreEqual(DriveHealthState.Healthy, DriveHealthEvaluator.Evaluate(Drive() with { SparePercent = 10, SpareThreshold = 10 }).State);
        }

        [TestMethod]
        public void HistoryIsLimitedAndKeepsNewestValues()
        {
            var history = new TelemetryHistory(10);
            for (int second = 0; second < 25; second++)
                history.Record(second * 1000, second, 50, null, null, null);
            Assert.AreEqual(10, history.Count);
            TelemetrySeries series = history.GetSeries(TelemetryMetric.Cpu, 24_000, TimeSpan.FromMinutes(5));
            Assert.AreEqual(15d, series.Minimum);
            Assert.AreEqual(24d, series.Maximum);
            Assert.AreEqual(24d, series.Current);
            Assert.AreEqual(19.5, series.Average!.Value, 0.001);
        }

        [TestMethod]
        public void HistoryRespectsRangeAndMissingValues()
        {
            var history = new TelemetryHistory(TelemetryHistory.DefaultCapacity);
            for (int second = 0; second <= 1200; second += 2)
                history.Record(second * 1000, second < 600 ? 90 : 10, 40, second % 4 == 0 ? 30 : null, null, 55);
            Assert.AreEqual(10d, history.GetSeries(TelemetryMetric.Cpu, 1_200_000, TimeSpan.FromMinutes(5)).Maximum);
            Assert.AreEqual(90d, history.GetSeries(TelemetryMetric.Cpu, 1_200_000, TimeSpan.FromMinutes(15)).Maximum);
            Assert.AreEqual(1, history.GetSeries(TelemetryMetric.Gpu, 1_200_000, TimeSpan.FromMinutes(5)).Segments.Count);
            TelemetrySeries none = history.GetSeries(TelemetryMetric.CpuTemperature, 1_200_000, TimeSpan.FromMinutes(5));
            Assert.IsNull(none.Average);
            Assert.AreEqual(0, none.Segments.Count);
        }

        [TestMethod]
        public void HistoryShowsBreaksAsGapsAndDropsOldCurrentValue()
        {
            var history = new TelemetryHistory(100);
            history.Record(0, 10, 10, 10, 10, 10);
            history.Record(1000, 10, 10, 10, 10, 10);
            history.Record(60_000, 20, 10, 10, 10, 10);
            TelemetrySeries series = history.GetSeries(TelemetryMetric.Cpu, 61_000, TimeSpan.FromMinutes(5));
            Assert.AreEqual(2, series.Segments.Count);
            Assert.AreEqual(20d, series.Current);
            Assert.IsNull(history.GetSeries(TelemetryMetric.Cpu, 120_000, TimeSpan.FromMinutes(5)).Current);
        }

        [TestMethod]
        public void HistoryLineIsReducedButKeepsPeakInNumbers()
        {
            var history = new TelemetryHistory(TelemetryHistory.DefaultCapacity);
            for (int second = 0; second < 3600; second++)
                history.Record(second * 1000L, second == 1800 ? 100 : 5, 0, null, null, null);
            TelemetrySeries series = history.GetSeries(TelemetryMetric.Cpu, 3_599_000, TimeSpan.FromMinutes(60));
            Assert.IsTrue(series.Segments.Sum(segment => segment.Count) <= 240);
            Assert.AreEqual(100d, series.Maximum);
            Assert.IsTrue(series.Segments[0].All(point => point.X is >= 0 and <= 1));
        }

        [TestMethod]
        public void LoadScaleUsesFixedSteps()
        {
            Assert.AreEqual(25d, TelemetryHistory.GetLoadScale(null));
            Assert.AreEqual(25d, TelemetryHistory.GetLoadScale(4));
            Assert.AreEqual(50d, TelemetryHistory.GetLoadScale(30));
            Assert.AreEqual(100d, TelemetryHistory.GetLoadScale(46));
        }
    }
}
