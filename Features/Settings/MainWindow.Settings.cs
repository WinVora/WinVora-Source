using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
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
using System.Threading.Tasks;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private Window? _settingsWindow;

        private TextBox? _settingsSearchBox;

        // Baut eine Einstellungs-Karte mit Überschrift und liefert das
        // StackPanel zurück, in das die eigentlichen Controls kommen -
        // vermeidet die Wiederholung von Border/Padding/Farben pro Karte.
        private Border MakeSettingsCard(string title, out StackPanel content)
        {
            return SettingsUiBuilder.CreateSection(title, RootGrid.Resources, out content);
        }

        // Kleines Label+Control-Paar (z.B. für ComboBoxen mit Beschriftung).
        private static void PreventClosedComboBoxWheelChange(ComboBox comboBox)
        {
            comboBox.AddHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler((_, args) =>
            {
                if (!comboBox.IsDropDownOpen)
                    args.Handled = true;
            }), handledEventsToo: true);
        }

        private Grid MakeLabeledControl(string label, FrameworkElement control)
            => SettingsUiBuilder.CreateLabeledControl(label, control, RootGrid.Resources);

        // Fenstergrößen zählen in echten Pixeln, die Oberfläche in skalierten.
        private int ToWindowPixels(double size) =>
            (int)Math.Ceiling(size * (RootGrid.XamlRoot?.RasterizationScale ?? 1d));

        // Wendet die gleiche dunkle Titelleiste wie beim Hauptfenster auch auf
        // Popup-Fenster (Einstellungen, Changelog) an - sonst zeigen die die
        // weiße Windows-Standardleiste, obwohl der Rest der App dunkel ist.
        private void StyleDarkWindow(Window window, int width, int height)
        {
            window.ExtendsContentIntoTitleBar = true;
            window.AppWindow.Resize(new Windows.Graphics.SizeInt32(width, height));
            window.Content.KeyDown += (_, args) =>
            {
                // Offene Auswahllisten und Dialoge behandeln die Taste vorher selbst.
                if (args.Handled || args.Key != Windows.System.VirtualKey.Escape) return;
                args.Handled = true;
                if (args.OriginalSource is TextBox { IsReadOnly: false, Text.Length: > 0 } input) input.Text = "";
                else DispatcherQueue.TryEnqueue(() => window.Close());
            };

            // Gleicher Mica-Effekt wie im Hauptfenster, damit Einstellungen-
            // und Changelog-Fenster optisch dazu passen statt flach zu wirken.
            if (_settings.UseMica && Microsoft.UI.Composition.SystemBackdrops.MicaController.IsSupported())
            {
                window.SystemBackdrop = new MicaBackdrop { Kind = Microsoft.UI.Composition.SystemBackdrops.MicaKind.BaseAlt };
            }

            ApplySecondaryWindowTitleBarColors(window, _isDarkTheme);
        }

        private static void ApplySecondaryWindowTitleBarColors(Window window, bool dark)
        {
            var titleBar = window.AppWindow.TitleBar;
            var fg = dark ? Microsoft.UI.Colors.White : Microsoft.UI.Colors.Black;
            byte rgb = dark ? (byte)0xFF : (byte)0x00;

            titleBar.BackgroundColor = Microsoft.UI.Colors.Transparent;
            titleBar.InactiveBackgroundColor = Microsoft.UI.Colors.Transparent;
            titleBar.ButtonBackgroundColor = Microsoft.UI.Colors.Transparent;
            titleBar.ButtonInactiveBackgroundColor = Microsoft.UI.Colors.Transparent;
            titleBar.ButtonForegroundColor = fg;
            titleBar.ButtonInactiveForegroundColor = Microsoft.UI.ColorHelper.FromArgb(0x80, rgb, rgb, rgb);
            titleBar.ButtonHoverBackgroundColor = Microsoft.UI.ColorHelper.FromArgb(0x30, rgb, rgb, rgb);
            titleBar.ButtonHoverForegroundColor = fg;
            titleBar.ButtonPressedBackgroundColor = Microsoft.UI.ColorHelper.FromArgb(0x50, rgb, rgb, rgb);
            titleBar.ButtonPressedForegroundColor = fg;
            titleBar.IconShowOptions = Microsoft.UI.Windowing.IconShowOptions.HideIconAndSystemMenu;

            // Keine eigene vollbreite Drag-Fläche setzen. WinUI reserviert den
            // rechten Caption-Bereich selbst zuverlässig für Minimieren,
            // Maximieren und Schließen – auch bei Skalierung und Themewechsel.
        }

        // Öffnet die Einstellungen und zeigt dort nur den gesuchten Bereich.
        private void OpenSettingsAt(string label)
        {
            SettingsButton_Click(this, new RoutedEventArgs());
            if (_settingsSearchBox is not { } box) return;
            void Apply() => box.Text = label;
            // Die Hervorhebung braucht den fertig aufgebauten Elementbaum.
            if (box.IsLoaded) Apply();
            else
            {
                void Loaded(object sender, RoutedEventArgs args)
                {
                    box.Loaded -= Loaded;
                    DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, Apply);
                }
                box.Loaded += Loaded;
            }
        }

        private void SettingsButton_Click(object sender, RoutedEventArgs e)
        {
            if (_settingsWindow != null)
            {
                _settingsWindow.Activate();
                WindowActivationService.ShowOwnedInFront(this, _settingsWindow);
                return;
            }

            _settingsWindow = new Window { Title = Localization.T("Settings.WindowTitle") };
            var settingsWindow = _settingsWindow;
            settingsWindow.Closed += (_, __) =>
            {
                SaveSecondaryWindowPlacement(settingsWindow, settingsWindow: true);
                _settingsWindow = null;
                _settingsSearchBox = null;
            };

            var root = new Grid
            {
                Background = (SolidColorBrush)RootGrid.Resources["AppRootBackgroundBrush"],
                UseLayoutRounding = true
            };
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(32) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RequestedTheme = _isDarkTheme ? ElementTheme.Dark : ElementTheme.Light;

            var panel = new StackPanel
            {
                Spacing = 18,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };

            panel.Children.Add(CreateSettingsHeader());
            var settingsSearchBox = AddSettingsSearch(panel);

            // Das Update steht ganz oben, damit es sofort ins Auge fällt.
            var (updateCard, updateContent) = CreateUpdateSettings(settingsWindow);
            var (appearanceCard, appearanceContent) = CreateAppearanceSettings(root);
            var (behaviorCard, behaviorContent) = CreateBehaviorSettings();
            var (securityCard, securityContent) = CreateSecuritySettings();
            var automationCard = CreateAutomationSettingsCard(out var automationContent);
            var (maintenanceCard, maintenanceContent) = CreateMaintenanceSettings(settingsWindow, root);
            AddSettingsSectionResets(settingsWindow, root, updateContent, appearanceContent, behaviorContent,
                automationContent, securityContent, maintenanceContent);

            foreach (var section in new[]
            {
                updateCard, appearanceCard, behaviorCard, automationCard, securityCard,
                CreateIgnoredUpdatesSettings(), maintenanceCard
            })
                panel.Children.Add(section);

            var scrollViewer = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(0, 0, 22, 0),
                Content = panel
            };
            // Der Inhalt läuft bis zur Fensterkante, statt darüber abgeschnitten zu werden.
            panel.Margin = new Thickness(0, 0, 0, 28);
            scrollViewer.Resources["ScrollBarSize"] = 16d;
            scrollViewer.Resources["ScrollBarVerticalThumbMinWidth"] = 10d;

            var categories = new (string Label, Border Target, string Glyph)[]
            {
                ("Updates", updateCard, "\uE895"),
                (Localization.T("Settings.Appearance"), appearanceCard, "\uE790"),
                (Localization.T("Settings.Behavior"), behaviorCard, "\uE713"),
                (Localization.T("Automation.Title"), automationCard, "\uE823"),
                (Localization.T("Common.Security"), securityCard, "\uEA18"),
                (Localization.T("Settings.Maintenance"), maintenanceCard, "\uE74D")
            };
            var navigationCard = CreateSettingsNavigation(categories, scrollViewer, settingsSearchBox);

            var contentHost = new Grid { Padding = new Thickness(22, 18, 18, 0), ColumnSpacing = 0 };
            contentHost.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            contentHost.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            contentHost.Children.Add(navigationCard);
            Grid.SetColumn(scrollViewer, 1);
            contentHost.Children.Add(scrollViewer);
            Grid.SetRow(contentHost, 1);

            var titleLabel = MakeTitleBarLabel(Localization.T("Settings.WindowTitle"));
            Grid.SetRow(titleLabel, 0);

            root.Children.Add(contentHost);
            root.Children.Add(titleLabel);

            AmbientBackground.Attach(root);
            InteractionEffects.Attach(root, () => FullMotion);
            settingsWindow.Content = root;
            int settingsWidth = Math.Max(_settings.SettingsWindowWidth, ToWindowPixels(760));
            int settingsHeight = Math.Max(_settings.SettingsWindowHeight, ToWindowPixels(720));
            StyleDarkWindow(settingsWindow, settingsWidth, settingsHeight);
            WindowActivationService.PlaceWindow(this, settingsWindow,
                _settings.SettingsWindowX, _settings.SettingsWindowY,
                settingsWidth, settingsHeight);
            settingsWindow.Activate();
            WindowActivationService.ShowOwnedInFront(this, settingsWindow);
        }

        private Grid CreateSettingsHeader()
        {
            var settingsHeader = new Grid { ColumnSpacing = 14, Margin = new Thickness(0, 2, 0, 4) };
            settingsHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            settingsHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            settingsHeader.Children.Add(new Border
            {
                Width = 46,
                Height = 46,
                CornerRadius = new CornerRadius(UiMetrics.ControlRadius),
                Background = (SolidColorBrush)RootGrid.Resources["AppAccentOverlay20"],
                Child = new FontIcon { Glyph = "\uE713", FontSize = 21, Foreground = (SolidColorBrush)RootGrid.Resources["AppAccentBrushLight"] }
            });
            var settingsHeading = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
            settingsHeading.Children.Add(new TextBlock
            {
                Text = Localization.T("Settings.Title"),
                TextWrapping = TextWrapping.Wrap,
                FontSize = 28,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
            });
            settingsHeading.Children.Add(new TextBlock
            {
                Text = Localization.T("Settings.CustomizeWinVoraToSuitYou"),
                TextWrapping = TextWrapping.Wrap,
                FontSize = 12,
                Foreground = (SolidColorBrush)RootGrid.Resources["AppMutedForegroundBrush"]
            });
            Grid.SetColumn(settingsHeading, 1);
            settingsHeader.Children.Add(settingsHeading);
            return settingsHeader;
        }

        // Blendet beim Tippen alle Karten aus, die nicht passen, und hebt Treffer hervor.
        private TextBox AddSettingsSearch(StackPanel panel)
        {
            var settingsSearchBox = new TextBox
            {
                PlaceholderText = Localization.T("Settings.SearchSettings"),
                MinHeight = 42,
                Padding = new Thickness(12, 11, 40, 8),
                VerticalContentAlignment = VerticalAlignment.Stretch,
                CornerRadius = new CornerRadius(UiMetrics.ControlRadius),
                Background = (SolidColorBrush)RootGrid.Resources["AppCardSurfaceBrush"],
                BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                BorderThickness = new Thickness(0)
            };
            _settingsSearchBox = settingsSearchBox;
            settingsSearchBox.Resources["TextControlBorderBrushFocused"] =
                (SolidColorBrush)RootGrid.Resources["AppAccentBrushLight"];
            settingsSearchBox.Resources["TextControlBorderBrushPointerOver"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            settingsSearchBox.Resources["TextControlBorderBrush"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(settingsSearchBox,
                Localization.T("Settings.SearchSettingsLabel"));
            var noSettingsResults = new TextBlock
            {
                Text = Localization.T("Settings.NoSettingsFound"),
                Foreground = (SolidColorBrush)RootGrid.Resources["AppFaintForegroundBrush"],
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 8, 0, 8),
                Visibility = Visibility.Collapsed
            };
            var clearSettingsSearch = new Button
            {
                Content = new FontIcon { Glyph = "\uE711", FontSize = 12 },
                Width = 34,
                Height = 34,
                Padding = new Thickness(0),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 5, 0),
                Visibility = Visibility.Collapsed
            };
            AutomationProperties.SetName(clearSettingsSearch, Localization.T("Settings.ClearSearch"));
            ToolTipService.SetToolTip(clearSettingsSearch,
                Localization.T("Settings.ClearSearch"));
            var highlightedText = new Dictionary<TextBlock, (Brush? Foreground, Windows.UI.Text.FontWeight Weight)>();
            void HighlightSearchMatches(DependencyObject rootElement, string query)
            {
                int childCount = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(rootElement);
                for (int index = 0; index < childCount; index++)
                {
                    var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(rootElement, index);
                    if (child is TextBlock textBlock)
                    {
                        if (!highlightedText.ContainsKey(textBlock))
                            highlightedText[textBlock] = (textBlock.Foreground, textBlock.FontWeight);
                        bool match = !string.IsNullOrWhiteSpace(query) &&
                            textBlock.Text.Contains(query, StringComparison.CurrentCultureIgnoreCase);
                        textBlock.Foreground = match
                            ? (SolidColorBrush)RootGrid.Resources["AppAccentBrushLight"]
                            : highlightedText[textBlock].Foreground;
                        textBlock.FontWeight = match
                            ? Microsoft.UI.Text.FontWeights.SemiBold
                            : highlightedText[textBlock].Weight;
                    }
                    HighlightSearchMatches(child, query);
                }
            }
            clearSettingsSearch.Click += (_, __) =>
            {
                settingsSearchBox.Text = "";
                settingsSearchBox.Focus(FocusState.Programmatic);
            };
            settingsSearchBox.TextChanged += (_, __) =>
            {
                string query = settingsSearchBox.Text.Trim();
                clearSettingsSearch.Visibility = string.IsNullOrWhiteSpace(query)
                    ? Visibility.Collapsed
                    : Visibility.Visible;
                int visibleCards = 0;
                foreach (var settingsCard in panel.Children.OfType<Border>().Where(border => border.Tag is string))
                {
                    string searchable = UiTextSearch.Collect(settingsCard);
                    bool matches = string.IsNullOrWhiteSpace(query) ||
                        searchable.Contains(query, StringComparison.CurrentCultureIgnoreCase);
                    settingsCard.Visibility = matches
                            ? Visibility.Visible
                            : Visibility.Collapsed;
                    settingsCard.BorderThickness = !string.IsNullOrWhiteSpace(query) && matches
                        ? new Thickness(1)
                        : new Thickness(0);
                    settingsCard.BorderBrush = !string.IsNullOrWhiteSpace(query) && matches
                        ? (SolidColorBrush)RootGrid.Resources["AppAccentBrushLight"]
                        : new SolidColorBrush(Microsoft.UI.Colors.Transparent);
                    if (settingsCard.Visibility == Visibility.Visible) visibleCards++;
                }
                noSettingsResults.Visibility = visibleCards == 0 ? Visibility.Visible : Visibility.Collapsed;
                HighlightSearchMatches(panel, query);
            };
            var settingsSearchHost = new Grid();
            settingsSearchHost.Children.Add(settingsSearchBox);
            settingsSearchHost.Children.Add(clearSettingsSearch);
            panel.Children.Add(settingsSearchHost);
            panel.Children.Add(noSettingsResults);
            return settingsSearchBox;
        }

        // Seitenleiste der Einstellungen. Die Markierung folgt Klick, Suche und Scrollen.
        private Border CreateSettingsNavigation(
            (string Label, Border Target, string Glyph)[] categories,
            ScrollViewer scrollViewer,
            TextBox settingsSearchBox)
        {
            var categoryNavigation = new StackPanel
            {
                Spacing = 6,
                Width = Math.Round(156 * (1 + (_uiSettings.TextScaleFactor - 1) * 0.6)),
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 2, 18, 0)
            };
            var categoryButtons = new List<Button>();
            var categoryTargets = new List<Border>();
            var categoryPill = new GlassPill(new Border { Style = GlassMaterial.Style("WinVoraGlassPillStyle") }, categoryNavigation);
            void SetActiveCategory(Button activeButton)
            {
                foreach (var button in categoryButtons)
                    AutomationProperties.SetItemStatus(button,
                        ReferenceEquals(button, activeButton) ? Localization.T("Nav.Selected") : "");
                categoryPill.MoveTo(activeButton, animate: FullMotion);
            }
            foreach (var category in categories)
            {
                var navigationButton = new Button
                {
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Padding = new Thickness(12, 9, 10, 9),
                    MinHeight = 40,
                    Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                    BorderThickness = new Thickness(0),
                    CornerRadius = new CornerRadius(UiMetrics.ControlRadius),
                    Content = new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 9,
                        Children =
                        {
                            new FontIcon { Glyph = category.Glyph, FontSize = 14 },
                            new TextBlock { Text = category.Label, FontSize = 13 }
                        }
                    }
                };
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(navigationButton, category.Label);
                categoryButtons.Add(navigationButton);
                categoryTargets.Add(category.Target);
                navigationButton.Click += (_, __) =>
                {
                    SetActiveCategory(navigationButton);
                    category.Target.StartBringIntoView(new BringIntoViewOptions
                    {
                        AnimationDesired = FullMotion,
                        VerticalAlignmentRatio = 0
                    });
                };
                categoryNavigation.Children.Add(navigationButton);
            }
            if (categoryButtons.Count > 0)
                SetActiveCategory(categoryButtons[0]);
            settingsSearchBox.TextChanged += (_, __) =>
            {
                int found = categoryTargets.FindIndex(target => target.Visibility == Visibility.Visible);
                if (found >= 0) SetActiveCategory(categoryButtons[found]);
            };
            // Beim Scrollen wandert die Markierung mit. Ganz unten gilt der letzte
            // Bereich, auch wenn er zu kurz ist, um oben anzukommen.
            scrollViewer.ViewChanged += (_, args) =>
            {
                if (args.IsIntermediate || !string.IsNullOrWhiteSpace(settingsSearchBox.Text)) return;
                int current = 0;
                if (scrollViewer.ScrollableHeight > 0 && scrollViewer.VerticalOffset >= scrollViewer.ScrollableHeight - 2)
                    current = categoryButtons.Count - 1;
                else
                    for (int index = 0; index < categoryTargets.Count; index++)
                        if (categoryTargets[index].TransformToVisual(scrollViewer).TransformPoint(default).Y <= 80)
                            current = index;
                SetActiveCategory(categoryButtons[current]);
            };

            var navigationCard = new Border
            {
                Style = GlassMaterial.Style("WinVoraGlassPanelStyle"),
                CornerRadius = new CornerRadius(UiMetrics.ControlRadius + UiMetrics.SpaceSm),
                Padding = new Thickness(UiMetrics.SpaceSm),
                Margin = new Thickness(0, 0, 18, 0),
                VerticalAlignment = VerticalAlignment.Top,
                Child = new Grid { Children = { categoryPill.Surface, categoryNavigation } }
            };
            categoryNavigation.Children.Add(new Border
            {
                Height = 1,
                Margin = new Thickness(4, 8, 4, 4),
                Background = (SolidColorBrush)RootGrid.Resources["AppOverlay22"]
            });
            categoryNavigation.Children.Add(new TextBlock
            {
                Text = Localization.T("Settings.ChangesAreSavedAutomatically"),
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(8, 4, 8, 4),
                Foreground = (SolidColorBrush)RootGrid.Resources["AppFaintForegroundBrush"]
            });
            categoryNavigation.Margin = new Thickness(0);
            return navigationCard;
        }
    }
}
