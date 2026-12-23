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
        private const string KofiUrl = "https://ko-fi.com/winvora";

        private async void ContactButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new ContentDialog
            {
                Title = Localization.T("Nav.Contact"),
                Content = Localization.T("Contact.Body"),
                CloseButtonText = Localization.T("Settings.Close"),
                XamlRoot = this.Content.XamlRoot
            };

            await dialog.ShowThemedAsync();
        }

        private async void KofiButton_Click(object sender, RoutedEventArgs e)
        {
            if (KofiUrl.Contains("DEINNAME"))
            {
                // Platzhalter wurde noch nicht ersetzt - Hinweis statt kaputtem Link.
                var placeholderDialog = new ContentDialog
                {
                    Title = Localization.T("Dialog.KofiMissing.Title"),
                    Content = Localization.T("Dialog.KofiMissing.Message"),
                    CloseButtonText = Localization.T("Settings.Close"),
                    XamlRoot = this.Content.XamlRoot
                };
                await placeholderDialog.ShowThemedAsync();
                return;
            }

            try
            {
                await Windows.System.Launcher.LaunchUriAsync(new Uri(KofiUrl));
            }
            catch (Exception ex)
            {
                Logger.LogError("KofiButton_Click", ex);
            }
        }
    }
}
