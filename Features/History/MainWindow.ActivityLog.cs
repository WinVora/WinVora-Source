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
        private void LogActivity(string iconGlyph, string textDe, string textEn, string result = "Successful",
            string? category = null, long? freedBytes = null)
        {
            _settings.ActivityLog.Insert(0, new ActivityLogEntry
            {
                TimestampUtc = DateTime.UtcNow,
                IconGlyph = iconGlyph,
                TextDe = textDe,
                TextEn = textEn,
                Result = result,
                Category = category,
                FreedBytes = freedBytes
            });

            // Genug Historie für Diagnose und Filter behalten, ohne die
            // unbegrenzt wächst.
            while (_settings.ActivityLog.Count > 100)
                _settings.ActivityLog.RemoveAt(_settings.ActivityLog.Count - 1);

            _settings.Save();
        }

        private void History_Click(object sender, RoutedEventArgs e)
        {
            if (!TrySetPage("History")) return;
            RenderHistoryPage();
        }

        private void HistoryChip_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is string filter)
            {
                _historyFilter = filter;
                RenderHistoryPage();
            }
        }
    }
}
