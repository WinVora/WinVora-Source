using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using WinVora;

namespace WinVora.Tests;

[TestClass]
public sealed class StartupTests
{
    private const string Ns = "xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\"";

    [TestMethod]
    public void ApprovalBytesMatchTheTaskManagerFormat()
    {
        var now = new DateTime(2026, 12, 23, 1, 2, 3, DateTimeKind.Utc);
        byte[] disabled = StartupApproval.Build(false, now, null);
        Assert.AreEqual(12, disabled.Length);
        Assert.AreEqual(3, disabled[0]);
        Assert.AreEqual(now.ToFileTimeUtc(), BitConverter.ToInt64(disabled, 4));
        Assert.IsTrue(AutostartService.IsDisabledByWindows(disabled));

        byte[] enabled = StartupApproval.Build(true, now, disabled);
        CollectionAssert.AreEqual(new byte[] { 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, enabled);
        Assert.IsFalse(AutostartService.IsDisabledByWindows(enabled));

        Assert.AreEqual(7, StartupApproval.Build(false, now, [6, 0, 0, 0])[0]);
        Assert.AreEqual(6, StartupApproval.Build(true, now, [7, 0, 0, 0])[0]);
    }

    [DataTestMethod]
    [DataRow("<LogonTrigger><Enabled>true</Enabled></LogonTrigger>", true)]
    [DataRow("<BootTrigger />", true)]
    [DataRow("<LogonTrigger><Enabled>false</Enabled></LogonTrigger>", false)]
    [DataRow("<TimeTrigger /><CalendarTrigger />", false)]
    [DataRow("<TimeTrigger /><BootTrigger />", true)]
    public void TaskParserFindsStartTriggers(string triggers, bool expected)
    {
        StartupTaskInfo? info = StartupTaskParser.Parse(
            $"<?xml version=\"1.0\" encoding=\"UTF-16\"?><Task {Ns}><Triggers>{triggers}</Triggers>" +
            "<Actions><Exec><Command>C:\\Program Files\\Demo\\demo.exe</Command><Arguments>/tray</Arguments></Exec></Actions></Task>");
        Assert.IsNotNull(info);
        Assert.AreEqual(expected, info.StartsAutomatically);
        Assert.AreEqual("\"C:\\Program Files\\Demo\\demo.exe\" /tray", info.Command);
    }

    [TestMethod]
    public void TaskParserHandlesComHandlersAndBrokenXml()
    {
        StartupTaskInfo? handler = StartupTaskParser.Parse(
            $"<Task {Ns}><Triggers><BootTrigger/></Triggers><Actions><ComHandler/></Actions></Task>");
        Assert.AreEqual("", handler?.Command);
        Assert.IsNull(StartupTaskParser.Parse("<Task><broken"));
        Assert.IsNull(StartupTaskParser.Parse(""));
    }

    [TestMethod]
    public void ElevatedStartupRequestRoundTrips()
    {
        string[] values = ElevatedActionService.BuildStartupToggleArguments(
            StartupSource.MachineFolder, "Müller \"Tray\" & Co.lnk", false);
        Assert.IsTrue(ElevatedActionService.TryParseStartupToggle(values, out var source, out string id, out bool enabled));
        Assert.AreEqual(StartupSource.MachineFolder, source);
        Assert.AreEqual("Müller \"Tray\" & Co.lnk", id);
        Assert.IsFalse(enabled);
    }

    [DataTestMethod]
    [DataRow("UserRun", "on", "Demo")]
    [DataRow("UserFolder", "on", "Demo")]
    [DataRow("1", "on", "Demo")]
    [DataRow("machinerun", "on", "Demo")]
    [DataRow("MachineRun", "true", "Demo")]
    [DataRow("MachineRun", "on", "")]
    [DataRow("MachineRun", "on", "a\nb")]
    [DataRow("ScheduledTask", "off", "\\Microsoft\\Windows\\Defrag\\ScheduledDefrag")]
    [DataRow("ScheduledTask", "off", "Demo")]
    public void ElevatedStartupRequestRejectsEverythingUnexpected(string source, string state, string id)
    {
        string encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(id));
        Assert.IsFalse(ElevatedActionService.TryParseStartupToggle(new[] { source, state, encoded }, out _, out _, out _));
    }

    [TestMethod]
    public void ElevatedStartupRequestRejectsBadEncodingAndCount()
    {
        Assert.IsFalse(ElevatedActionService.TryParseStartupToggle(new[] { "MachineRun", "on", "%%%" }, out _, out _, out _));
        Assert.IsFalse(ElevatedActionService.TryParseStartupToggle(new[] { "MachineRun", "on" }, out _, out _, out _));
        string tooLong = Convert.ToBase64String(Encoding.UTF8.GetBytes(new string('a', 600)));
        Assert.IsFalse(ElevatedActionService.TryParseStartupToggle(new[] { "MachineRun", "on", tooLong }, out _, out _, out _));
    }

    // Liest nur. Fehlende Rechte oder leere Quellen sind auf jedem PC erlaubt.
    [TestMethod]
    public void EveryStartupSourceCanBeRead()
    {
        foreach (StartupItem item in StartupSourceService.GetAll())
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(item.Id));
            Assert.IsNotNull(StartupSourceService.Find(item.Source, item.Id));
            if (item.Source == StartupSource.ScheduledTask) break;
        }
        foreach (StartupItem task in StartupSourceService.Read(StartupSource.ScheduledTask))
            Assert.AreEqual(StartupTaskParser.IsMicrosoftTask(task.Id), task.ReadOnly);
    }
}
