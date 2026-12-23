using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Threading.Tasks;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private bool _restorePointRunning;

        private async Task<RestorePointResult> CreateRestorePointAsync()
        {
            if (_restorePointRunning) return RestorePointResult.Failed;
            _restorePointRunning = true;
            SetGlobalStatus(Localization.T("Restore.Running"));
            try
            {
                RestorePointResult result = await ElevatedActionService.RunCreateRestorePointElevatedAsync();
                Logger.Log($"Wiederherstellungspunkt: {result}");
                if (result == RestorePointResult.Created)
                    LogActivity("\uE777", "Wiederherstellungspunkt erstellt", "Restore point created");
                return result;
            }
            finally
            {
                _restorePointRunning = false;
                SetGlobalStatus(null);
            }
        }

        private static string DescribeRestorePoint(RestorePointResult result) => Localization.T(result switch
        {
            RestorePointResult.Created => "Restore.Created",
            RestorePointResult.RecentPointExists => "Restore.Recent",
            RestorePointResult.ProtectionOff => "Restore.Off",
            RestorePointResult.Cancelled => "Restore.Cancelled",
            _ => "Restore.Failed"
        });

        private static InfoBarSeverity GetRestorePointSeverity(RestorePointResult result) => result switch
        {
            RestorePointResult.Created => InfoBarSeverity.Success,
            RestorePointResult.RecentPointExists => InfoBarSeverity.Informational,
            _ => InfoBarSeverity.Warning
        };

        // Angebot vor Deinstallation und Sammel-Updates. false bricht den Vorgang ab.
        private async Task<bool> OfferRestorePointAsync()
        {
            if (!_settings.OfferRestorePoint) return true;

            var offer = CommonUiBuilder.CreateConfirmation(
                RootGrid.XamlRoot,
                Localization.T("Restore.OfferTitle"),
                Localization.T("Restore.OfferText"),
                Localization.T("Restore.OfferCreate"),
                Localization.T("Common.Cancel"));
            offer.SecondaryButtonText = Localization.T("Restore.OfferSkip");
            offer.DefaultButton = ContentDialogButton.Primary;
            ContentDialogResult choice = await offer.ShowThemedAsync();
            if (choice == ContentDialogResult.None) return false;
            if (choice == ContentDialogResult.Secondary) return true;

            RestorePointResult result = await CreateRestorePointAsync();
            if (result is RestorePointResult.Created or RestorePointResult.RecentPointExists)
            {
                ShowInfo(DescribeRestorePoint(result), GetRestorePointSeverity(result));
                return true;
            }
            var proceed = CommonUiBuilder.CreateConfirmation(
                RootGrid.XamlRoot,
                Localization.T("Restore.ProceedTitle"),
                DescribeRestorePoint(result),
                Localization.T("Restore.Proceed"),
                Localization.T("Common.Cancel"));
            return await proceed.ShowThemedAsync() == ContentDialogResult.Primary;
        }

        private void AddRestorePointSettings(StackPanel content)
        {
            var offer = new ToggleSwitch
            {
                Header = Localization.T("Restore.Setting"),
                IsOn = _settings.OfferRestorePoint,
                OnContent = Localization.T("Settings.On"),
                OffContent = Localization.T("Settings.Off")
            };
            offer.Toggled += (_, __) =>
            {
                _settings.OfferRestorePoint = offer.IsOn;
                _settings.Save();
            };
            content.Children.Add(offer);

            var status = new InfoBar { IsClosable = false, IsOpen = false };
            var create = new Button { Content = Localization.T("Restore.Button"), HorizontalAlignment = HorizontalAlignment.Left };
            create.Click += async (_, __) =>
            {
                create.IsEnabled = false;
                status.Severity = InfoBarSeverity.Informational;
                status.Message = Localization.T("Restore.Running");
                status.IsOpen = true;
                RestorePointResult result = await CreateRestorePointAsync();
                status.Severity = GetRestorePointSeverity(result);
                status.Message = DescribeRestorePoint(result);
                create.IsEnabled = true;
            };
            content.Children.Add(create);
            content.Children.Add(status);
        }
    }
}
