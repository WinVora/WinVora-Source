using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.ViewManagement;
using ToolkitControls = CommunityToolkit.WinUI.Controls;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private void ShowInfo(string message, InfoBarSeverity severity = InfoBarSeverity.Informational)
        {
            _infoBarDismissCancellation?.Cancel();
            _infoBarDismissCancellation?.Dispose();
            _infoBarDismissCancellation = null;

            AppInfoBar.Message = message;
            AppInfoBar.Content = null;
            AppInfoBar.ActionButton = null;
            AppInfoBar.Severity = severity;
            AppInfoBar.IsOpen = true;

            // Abschluss- und Erfolgshinweise verschwinden von selbst. Warnungen
            // und Fehler bleiben offen, bis sie bewusst geschlossen werden.
            if (severity is InfoBarSeverity.Informational or InfoBarSeverity.Success)
            {
                _infoBarDismissCancellation = new CancellationTokenSource();
                var progress = new ProgressBar
                {
                    Minimum = 0,
                    Maximum = 100,
                    Value = 100,
                    Height = 3
                };
                var content = new StackPanel { Spacing = 5 };
                content.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap });
                content.Children.Add(progress);
                AppInfoBar.Message = "";
                AppInfoBar.Content = content;
                _ = AnimateUndoProgressAsync(progress, _infoBarDismissCancellation.Token);
                _ = DismissInfoBarAfterDelayAsync(_infoBarDismissCancellation.Token);
            }

        }

        private void ShowUndoInfo(string message, Action undo)
        {
            ShowInfo(message, InfoBarSeverity.Informational);
            var progress = new ProgressBar
            {
                Minimum = 0,
                Maximum = 100,
                Value = 100,
                Height = 3
            };
            var content = new StackPanel { Spacing = 5 };
            content.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap });
            content.Children.Add(progress);
            AppInfoBar.Message = "";
            AppInfoBar.Content = content;
            var undoButton = new Button
            {
                Content = Localization.CurrentLanguage == "en" ? "Undo" : "Rückgängig",
                Padding = new Thickness(10, 5, 10, 5)
            };
            undoButton.Click += (_, __) =>
            {
                undo();
                AppInfoBar.IsOpen = false;
                AppInfoBar.ActionButton = null;
            };
            AppInfoBar.ActionButton = undoButton;
            if (_infoBarDismissCancellation != null)
                _ = AnimateUndoProgressAsync(progress, _infoBarDismissCancellation.Token);
        }

        private static async Task AnimateUndoProgressAsync(
            ProgressBar progress,
            CancellationToken cancellationToken)
        {
            try
            {
                const int steps = 100;
                for (int step = steps; step >= 0; step--)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    progress.Value = step;
                    await Task.Delay(100, cancellationToken);
                }
            }
            catch (OperationCanceledException) { }
        }

        private async Task DismissInfoBarAfterDelayAsync(CancellationToken cancellationToken)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(10), cancellationToken);
                if (!cancellationToken.IsCancellationRequested)
                    AppInfoBar.IsOpen = false;
            }
            catch (OperationCanceledException)
            {
                // Ein neuer Hinweis ersetzt den vorherigen Timer.
            }
        }

        private async Task<bool> ConfirmResetAsync(XamlRoot? dialogRoot = null)
        {
            var dialog = new ContentDialog
            {
                Title = Localization.T("Dialog.Reset.Title"),
                Content = Localization.T("Dialog.Reset.Message"),
                PrimaryButtonText = Localization.T("Dialog.Reset.Action"),
                CloseButtonText = Localization.T("Common.Cancel"),
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = dialogRoot ?? this.Content.XamlRoot
            };

            var result = await dialog.ShowThemedAsync();
            return result == ContentDialogResult.Primary;
        }

        private async Task<bool> ConfirmAsync(string title, string message, string? primaryButtonText = null, bool respectDeleteConfirmationSetting = true, XamlRoot? dialogRoot = null)
        {
            if (respectDeleteConfirmationSetting && !_settings.ShowDeleteConfirmations) return true;

            var dialog = new ContentDialog
            {
                Title = title,
                Content = message,
                PrimaryButtonText = primaryButtonText ?? (Localization.CurrentLanguage == "en" ? "Delete" : "Löschen"),
                CloseButtonText = Localization.T("Common.Cancel"),
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = dialogRoot ?? this.Content.XamlRoot
            };

            var result = await dialog.ShowThemedAsync();
            return result == ContentDialogResult.Primary;
        }

        private void SetGlobalStatus(string? message)
        {
            GlobalStatusBar.Visibility = string.IsNullOrWhiteSpace(message) ? Visibility.Collapsed : Visibility.Visible;
            GlobalStatusText.Text = message ?? "";
            GlobalStatusRing.IsActive = !string.IsNullOrWhiteSpace(message);
        }
    }
}
