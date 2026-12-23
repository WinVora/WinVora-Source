using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace WinVora.Tests;

[TestClass]
public sealed class TestEnvironment
{
    private static string _directory = "";

    // Vor allen Tests: Protokoll und Daten landen in einem eigenen Ordner statt in den echten.
    [AssemblyInitialize]
    public static void UseSeparateData(TestContext _)
    {
        _directory = Path.Combine(Path.GetTempPath(), "WinVora.Tests.Data." + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        AppDataPaths.UseTestRoot(_directory);
    }

    [AssemblyCleanup]
    public static void RemoveSeparateData()
    {
        if (Directory.Exists(_directory)) Directory.Delete(_directory, recursive: true);
    }

    [TestMethod]
    public void TestsNeverWriteToTheRealLog() =>
        StringAssert.StartsWith(Logger.GetLogFilePath(), _directory);
}
