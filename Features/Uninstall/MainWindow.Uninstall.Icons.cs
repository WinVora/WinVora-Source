using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ToolkitControls = CommunityToolkit.WinUI.Controls;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private void LoadVisibleUninstallIcons()
        {
            double viewportTop = MainContentScrollViewer.VerticalOffset;
            double viewportBottom = viewportTop + MainContentScrollViewer.ViewportHeight + 240;
            foreach (var pair in _uninstallIconCards)
            {
                if (pair.Key.Visibility != Visibility.Visible || _loadedUninstallIcons.Contains(pair.Key)) continue;
                try
                {
                    double y = pair.Key.TransformToVisual(UninstallPanel).TransformPoint(new Windows.Foundation.Point()).Y;
                    if (y + pair.Key.ActualHeight >= viewportTop && y <= viewportBottom)
                        LoadUninstallIconOnDemand(pair.Key, pair.Value);
                }
                catch (Exception ex)
                {
                    Logger.LogErrorOnce("Sichtbares Programmsymbol bestimmen", ex);
                }
            }
        }

        private void LoadUninstallIconOnDemand(ToolkitControls.SettingsCard card, InstalledProgram program)
        {
            if (!_loadedUninstallIcons.Add(card)) return;
            _ = ResolveAndLoadCardIconAsync(card, program);
        }

        private async Task ResolveAndLoadCardIconAsync(ToolkitControls.SettingsCard card, InstalledProgram program)
        {
            string iconPath = await Task.Run(() => InstalledProgramsService.ResolveIconPathForProgram(program));
            if (!string.IsNullOrWhiteSpace(iconPath) && card.XamlRoot != null)
                await LoadCardIconAsync(card, iconPath);
        }

        // Lädt asynchron das echte App-Icon nach und ersetzt den Platzhalter, falls gefunden.
        private async Task LoadCardIconAsync(ToolkitControls.SettingsCard card, string iconPath)
        {
            if (string.IsNullOrWhiteSpace(iconPath)) return;

            try
            {
                var pngBytes = await Task.Run(() => IconExtractionService.ExtractIconPngBytes(iconPath));
                if (pngBytes == null) return;

                var bitmap = await BytesToBitmapImageAsync(pngBytes);
                if (bitmap == null) return;

                card.HeaderIcon = new ImageIcon { Source = bitmap, Width = 34, Height = 34 };
            }
            catch
            {
                // Icon bleibt einfach der Platzhalter
            }
        }

        private async Task<BitmapImage?> BytesToBitmapImageAsync(byte[] pngBytes)
        {
            try
            {
                using var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
                using (var writer = new Windows.Storage.Streams.DataWriter(stream.GetOutputStreamAt(0)))
                {
                    writer.WriteBytes(pngBytes);
                    await writer.StoreAsync();
                    await writer.FlushAsync();
                }
                stream.Seek(0);

                var bitmap = new BitmapImage();
                await bitmap.SetSourceAsync(stream);
                return bitmap;
            }
            catch
            {
                return null;
            }
        }
    }
}
