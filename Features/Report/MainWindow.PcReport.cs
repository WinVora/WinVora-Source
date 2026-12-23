using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private PerformanceAnalysisResult? _lastPerformanceResult;
        private bool _pcReportRunning;

        private async void PcReport_Click(object sender, RoutedEventArgs e) => await CreatePcReportAsync();

        private async Task CreatePcReportAsync()
        {
            if (_pcReportRunning) return;
            _pcReportRunning = true;
            try
            {
                var includePersonal = new CheckBox { Content = Localization.T("Report.IncludePersonal") };
                var content = new StackPanel { Spacing = UiMetrics.SpaceMd };
                content.Children.Add(TransferText(Localization.T("Report.Description")));
                content.Children.Add(includePersonal);
                content.Children.Add(TransferText(Localization.T("Report.PersonalHint"), hint: true));
                var dialog = CommonUiBuilder.CreateConfirmation(RootGrid.XamlRoot, Localization.T("Report.Title"),
                    content, Localization.T("Report.Create"), Localization.T("Common.Cancel"));
                dialog.DefaultButton = ContentDialogButton.Primary;
                if (await dialog.ShowThemedAsync() != ContentDialogResult.Primary) return;

                bool personal = includePersonal.IsChecked == true;
                SetGlobalStatus(Localization.T("Report.Collecting"));
                var token = _startupCancellation.Token;
                SystemInfoSnapshot snapshot = (await EnsureFullSystemSnapshotAsync(token)).Clone();
                await SystemInfoProvider.RefreshSectionAsync(snapshot, SystemInfoSection.Security, token);
                var (drives, startup) = await Task.Run(() => (DriveHealthService.Read(), StartupSourceService.GetAll()), token);
                var sections = BuildPcReportSections(snapshot, drives, startup, personal);
                if (!personal)
                    sections = PcReportBuilder.Redact(sections, new[]
                    {
                        snapshot.ComputerName, snapshot.UserName, Environment.UserName, Environment.MachineName
                    }, "…");
                string html = PcReportBuilder.Build(Localization.T("Report.Title"),
                    Localization.F("Report.Intro", DateTime.Now.ToString("g"), CurrentVersion) +
                    (personal ? "" : " " + Localization.T("Report.PersonalHidden")),
                    sections, Localization.CurrentLanguage);
                SetGlobalStatus(null);
                if (await ReportExportService.SaveAsync(this, $"WinVora-PC-Bericht-{DateTime.Now:yyyyMMdd}", "HTML", ".html", html))
                    ShowInfo(Localization.T("Report.Saved"), InfoBarSeverity.Success);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                Logger.LogError("PC-Bericht erstellen", ex);
                ShowInfo(Localization.T("Report.Failed"), InfoBarSeverity.Error);
            }
            finally
            {
                _pcReportRunning = false;
                if (!_isUpdatingWinget) SetGlobalStatus(null);
            }
        }

        private IReadOnlyList<PcReportSection> BuildPcReportSections(SystemInfoSnapshot s,
            IReadOnlyList<DriveHealth> drives, IReadOnlyList<StartupItem> startup, bool personal)
        {
            string unavailable = Localization.T("Drive.NotAvailable");
            var sections = new List<PcReportSection>();
            void Add(string key, IEnumerable<(string, string)> rows) => sections.Add(new PcReportSection(Localization.T(key), rows.ToList()));

            if (personal)
                Add("Report.Personal", new[]
                {
                    (Localization.T("Report.ComputerName"), s.ComputerName), (Localization.T("Report.UserName"), s.UserName),
                    (Localization.T("Report.SerialNumber"), s.SerialNumber)
                }.Concat(s.NetworkAdapters.Select(adapter =>
                    (adapter.Name, $"IPv4 {adapter.IPv4}\nMAC {adapter.MacAddress}\nGateway {adapter.Gateway}\nDNS {adapter.Dns}"))));

            Add("Report.Hardware", new[]
            {
                (Localization.T("Report.Device"), $"{s.Manufacturer} {s.Model}".Trim()),
                (Localization.T("Stat.Cpu"), $"{s.CpuName}\n{Localization.F("Report.Cores", s.CpuCores, s.CpuThreads)}"),
                (Localization.T("Stat.Ram"), s.RamTotal)
            }.Concat(s.Gpus.Select(gpu => (Localization.T("Stat.Gpu"), gpu)))
             .Concat(new[] { ("Mainboard", s.Mainboard), ("BIOS", s.BiosVersion) }));

            Add("Report.Windows", new[]
            {
                ("Windows", $"{s.WindowsEdition} {s.WindowsVersion} (Build {s.BuildNumber})"),
                (Localization.T("Report.InstallDate"), s.InstallDate), (Localization.T("Report.LastUpdate"), s.LastUpdate),
                (Localization.T("Report.Activation"), s.ActivationStatus)
            });

            Add("Report.Drives", s.Drives.Select(drive => (drive.Name, Localization.F("Report.FreeOf", drive.FreeSpace, drive.TotalSize)))
                .Concat(drives.Select(drive =>
                {
                    var (state, issue) = DriveHealthEvaluator.Evaluate(drive);
                    return (drive.Name, string.Join("\n", new[]
                    {
                        Localization.T($"Drive.State{state}"),
                        DescribeDriveIssue(issue, drive),
                        $"{Localization.T("Drive.Temperature")}: {(drive.Temperature is { } temperature ? $"{temperature:0} °C" : unavailable)}",
                        $"{Localization.T("Drive.Life")}: {(drive.RemainingLife is { } life ? $"{life:0} %" : unavailable)}",
                        $"{Localization.T("Drive.Hours")}: {(drive.PowerOnHours is { } hours ? $"{hours:N0} h" : unavailable)}"
                    }.Where(line => line.Length > 0)));
                })));

            Add("Report.Security", new[]
            {
                (Localization.T("Report.Antivirus"), s.DefenderStatus), ("Firewall", s.FirewallStatus), ("Secure Boot", s.SecureBoot),
                ("TPM", s.TpmVersion), ("BitLocker", s.BitLockerStatus)
            });

            // Befehlszeilen bleiben weg, sie können Zugangsdaten und Namen enthalten.
            // Die vielen Aufgaben von Windows selbst nur zählen, sonst geht der Rest unter.
            var ownStartup = startup.Where(item => !item.ReadOnly).ToList();
            Add("Report.Startup", ownStartup.OrderByDescending(item => item.Enabled).ThenBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(item => (item.Name, Localization.T(item.Enabled ? "Report.StartupOn" : "Report.StartupOff")))
                .Append((Localization.T("Report.StartupWindows"), (startup.Count - ownStartup.Count).ToString())));

            if (_lastPerformanceResult is { } check)
                Add("Report.Check", new[]
                {
                    (Localization.T("Report.CheckedAt"), check.CheckedAt.ToString("g")),
                    (Localization.T("Report.CheckPassed"), check.PassedChecks.Count.ToString())
                }.Concat(check.Findings.OrderByDescending(finding => finding.Severity).Select(finding => (finding.Title, finding.Description))));
            else
                Add("Report.Check", new[] { (Localization.T("Report.CheckedAt"), Localization.T("Report.NoCheck")) });
            return sections;
        }
    }
}
