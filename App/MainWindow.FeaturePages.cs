namespace WinVora
{
    public sealed partial class MainWindow
    {
        // Seiten und Kacheln, die ganz im Code entstehen und kein Gegenstück in der XAML-Datei haben.
        private void AddFeaturePages()
        {
            BuildInternetPanel();
            PageContentHost.Children.Add(_internetPanel);
            PageContentHost.Children.Add(_privacyPanel);
            PerformancePanel.Children.Insert(1, _slowPcHost);
            _ = ObserveBackgroundTaskAsync(LoadBootTimeAsync(), "Startzeit laden");
        }
    }
}
