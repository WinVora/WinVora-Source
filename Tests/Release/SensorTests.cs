using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WinVora.Tests;

[TestClass]
public class SensorTests
{
    private static readonly HardwareReadings Complete = new() { CpuTemperature = 50, CpuClockMhz = 4000, CpuPowerWatts = 40 };
    private static readonly HardwareReadings Partial = new() { CpuTemperature = 50 };

    [TestMethod]
    public void RestartIsOnlyOfferedWhenItCanHelp()
    {
        Assert.AreEqual(SensorAvailability.Complete, SensorAvailabilityEvaluator.Evaluate(Complete, elevated: false, driverInstalled: false));
        Assert.AreEqual(SensorAvailability.NeedsElevation, SensorAvailabilityEvaluator.Evaluate(Partial, elevated: false, driverInstalled: true));
        Assert.AreEqual(SensorAvailability.NotReported, SensorAvailabilityEvaluator.Evaluate(Partial, elevated: true, driverInstalled: true));
        Assert.AreEqual(SensorAvailability.DriverMissing, SensorAvailabilityEvaluator.Evaluate(Partial, elevated: false, driverInstalled: false));
        Assert.AreEqual(SensorAvailability.DriverMissing, SensorAvailabilityEvaluator.Evaluate(Partial, elevated: true, driverInstalled: false));
        foreach (string state in Enum.GetNames<SensorAvailability>().Where(name => name != "Complete"))
            Assert.IsTrue(Localization.All.ContainsKey($"Sensor.{state}"), state);
    }

    [TestMethod]
    public void HandoverArgumentsAreValidated()
    {
        Assert.IsTrue(ElevatedRestart.TryGetPreviousProcess(new[] { "WinVora.exe", "--restart-elevated", "4711" }, out int id));
        Assert.AreEqual(4711, id);
        foreach (string[] arguments in new[]
                 {
                     new[] { "WinVora.exe" }, new[] { "--restart-elevated" }, new[] { "--restart-elevated", "abc" },
                     new[] { "--restart-elevated", "-5" }, new[] { "--restart-elevated", "0" },
                     new[] { "--restart-elevated", Environment.ProcessId.ToString() }
                 })
            Assert.IsFalse(ElevatedRestart.TryGetPreviousProcess(arguments, out _), string.Join(' ', arguments));
        Assert.IsFalse(ElevatedActionService.IsHelperInvocation(new[] { "--restart-elevated", "4711" }));
    }

    [TestMethod]
    public async Task HandoverNeverWaitsForForeignOrFinishedProcesses()
    {
        using var other = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c ping -n 30 127.0.0.1")
            { CreateNoWindow = true })!;
        try
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            await ElevatedRestart.WaitForPreviousInstanceAsync(new[] { "--restart-elevated", other.Id.ToString() });
            await ElevatedRestart.WaitForPreviousInstanceAsync(new[] { "--restart-elevated", int.MaxValue.ToString() });
            Assert.IsTrue(watch.Elapsed < TimeSpan.FromSeconds(5));
        }
        finally { other.Kill(entireProcessTree: true); }
    }
}
