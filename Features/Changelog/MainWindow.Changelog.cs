using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        private int _visibleChangelogCardCount;

        private void ChangelogButton_Click(object sender, RoutedEventArgs e)
        {
            if (_changelogWindow != null)
            {
                _changelogWindow.Activate();
                WindowActivationService.ShowOwnedInFront(this, _changelogWindow);
                return;
            }

            _changelogWindow = new Window
            {
                Title = Localization.T("Changelog.WindowTitle")
            };
            var changelogWindow = _changelogWindow;
            changelogWindow.Closed += (_, __) =>
            {
                SaveSecondaryWindowPlacement(changelogWindow, settingsWindow: false);
                _changelogWindow = null;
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
                Spacing = 14
            };

            var changelogHeader = new Grid { ColumnSpacing = 14, Margin = new Thickness(0, 2, 0, 6) };
            changelogHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            changelogHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            changelogHeader.Children.Add(new Border
            {
                Width = 46,
                Height = 46,
                CornerRadius = new CornerRadius(UiMetrics.ControlRadius),
                Background = (SolidColorBrush)RootGrid.Resources["AppAccentOverlay20"],
                Child = new FontIcon { Glyph = "\uE81C", FontSize = 21, Foreground = (SolidColorBrush)RootGrid.Resources["AppAccentBrushLight"] }
            });
            var changelogHeading = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
            changelogHeading.Children.Add(new TextBlock { Text = Localization.T("Changelog.WindowTitle"), TextWrapping = TextWrapping.Wrap, FontSize = 28, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            changelogHeading.Children.Add(new TextBlock
            {
                Text = Localization.T("Changelog.WhatNewInWinVora"),
                FontSize = 12,
                Foreground = (SolidColorBrush)RootGrid.Resources["AppMutedForegroundBrush"]
            });
            Grid.SetColumn(changelogHeading, 1);
            changelogHeader.Children.Add(changelogHeading);
            panel.Children.Add(changelogHeader);
            _visibleChangelogCardCount = 0;

            foreach (var entry in ChangelogEntries.For(CurrentVersion))
                panel.Children.Add(MakeChangelogCard(entry.Title, entry.De, entry.En));

            var olderReleasesButton = new Button
            {
                Content = Localization.T("Changelog.ViewOlderReleasesOnGitHub"),
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            olderReleasesButton.Click += (_, __) => Process.Start(new ProcessStartInfo(
                "https://github.com/WinVora/WinVora-Releases/releases") { UseShellExecute = true });
            panel.Children.Add(olderReleasesButton);

            var scrollViewer = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(0, 0, 22, 0),
                // Der Text enthält nichts Bedienbares und wäre per Tastatur sonst nicht scrollbar.
                IsTabStop = true,
                UseSystemFocusVisuals = true,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Content = panel
            };
            AutomationProperties.SetName(scrollViewer, Localization.T("Changelog.WindowTitle"));
            panel.Margin = new Thickness(0, 0, 0, 28);
            scrollViewer.Resources["ScrollBarSize"] = 16d;
            scrollViewer.Resources["ScrollBarVerticalThumbMinWidth"] = 10d;

            var contentHost = new Grid { Padding = new Thickness(28, 18, 18, 0) };
            contentHost.Children.Add(scrollViewer);
            Grid.SetRow(contentHost, 1);

            var titleLabel = MakeTitleBarLabel(Localization.T("Changelog.WindowTitle"));
            Grid.SetRow(titleLabel, 0);

            root.Children.Add(contentHost);
            root.Children.Add(titleLabel);

            AmbientBackground.Attach(root);
            InteractionEffects.Attach(root, () => FullMotion);
            changelogWindow.Content = root;
            int changelogWidth = Math.Max(_settings.ChangelogWindowWidth, ToWindowPixels(560));
            int changelogHeight = Math.Max(_settings.ChangelogWindowHeight, ToWindowPixels(600));
            StyleDarkWindow(changelogWindow, changelogWidth, changelogHeight);
            WindowActivationService.PlaceWindow(this, changelogWindow,
                _settings.ChangelogWindowX, _settings.ChangelogWindowY,
                changelogWidth, changelogHeight);
            changelogWindow.Activate();
            WindowActivationService.ShowOwnedInFront(this, changelogWindow);
        }

        private Border MakeChangelogCard(string title, string textDe, string? textEn = null)
        {
            _visibleChangelogCardCount++;
            var text = Localization.CurrentLanguage == "en" && textEn != null ? textEn : textDe;
            bool isCurrent = title == $"Version {CurrentVersion}";

            var card = new Border
            {
                Visibility = _visibleChangelogCardCount <= 4 ? Visibility.Visible : Visibility.Collapsed,
                CornerRadius = new CornerRadius(UiMetrics.CardRadius),
                Padding = new Thickness(20),
                Background = isCurrent
                    ? (SolidColorBrush)RootGrid.Resources["AppAccentOverlay10"]
                    : (SolidColorBrush)RootGrid.Resources["AppOverlay18"],
                BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                BorderThickness = new Thickness(0)
            };

            var content = new StackPanel
            {
                Spacing = 10
            };

            var versionHeader = new Grid { ColumnSpacing = 10 };
            versionHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            versionHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            versionHeader.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 19,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = (SolidColorBrush)RootGrid.Resources["AppForegroundBrush"]
            });
            if (isCurrent)
            {
                var badges = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    VerticalAlignment = VerticalAlignment.Center
                };
                badges.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(UiMetrics.BadgeRadius),
                    Padding = new Thickness(9, 4, 9, 4),
                    Background = (SolidColorBrush)RootGrid.Resources["AppOverlay30"],
                    Child = new TextBlock
                    {
                        Text = Localization.T("Changelog.Current"),
                        FontSize = 11,
                        FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                        Foreground = (SolidColorBrush)RootGrid.Resources["AppForegroundBrush"]
                    }
                });
                if (IsBetaBuild)
                {
                    badges.Children.Add(new Border
                    {
                        CornerRadius = new CornerRadius(UiMetrics.BadgeRadius),
                        Padding = new Thickness(9, 4, 9, 4),
                        Background = (SolidColorBrush)RootGrid.Resources["AppAccentOverlay20"],
                        Child = new TextBlock
                        {
                            Text = "BETA",
                            FontSize = 11,
                            FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                            Foreground = (SolidColorBrush)RootGrid.Resources["AppAccentBrushLight"]
                        }
                    });
                }
                Grid.SetColumn(badges, 1);
                versionHeader.Children.Add(badges);
            }
            content.Children.Add(versionHeader);

            var bulletList = new StackPanel { Spacing = 8 };
            var bulletItems = new List<string>();

            foreach (var rawLine in text.Replace("\r", "").Split('\n'))
            {
                var line = rawLine.Trim();
                if (line.StartsWith("•", StringComparison.Ordinal))
                {
                    bulletItems.Add(line.TrimStart('•', ' '));
                }
                else if (!string.IsNullOrWhiteSpace(line) && bulletItems.Count > 0)
                {
                    bulletItems[^1] += " " + line;
                }
            }

            bool english = Localization.CurrentLanguage == "en";
            foreach (var category in bulletItems.GroupBy(item => ChangelogUiBuilder.CategoryFor(item, english)))
            {
                bulletList.Children.Add(new TextBlock
                {
                    Text = category.Key,
                    FontSize = 13,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    Foreground = (SolidColorBrush)RootGrid.Resources["AppAccentBrushLight"],
                    Margin = new Thickness(0, 8, 0, 2)
                });
                foreach (var item in category)
                {
                    var row = new Grid { ColumnSpacing = 10 };
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    var bullet = new TextBlock { Text = "•", FontSize = 15, Foreground = (SolidColorBrush)RootGrid.Resources["AppAccentBrush"] };
                    var body = new TextBlock
                    {
                        Text = ChangelogUiBuilder.RemoveCategoryPrefix(item),
                        FontSize = 14,
                        LineHeight = 21,
                        TextWrapping = TextWrapping.Wrap,
                        Foreground = (SolidColorBrush)RootGrid.Resources["AppForegroundCC"]
                    };
                    Grid.SetColumn(body, 1);

                    row.Children.Add(bullet);
                    row.Children.Add(body);
                    bulletList.Children.Add(row);
                }
            }

            if (title != $"Version {CurrentVersion}" && bulletItems.Count > 6)
            {
                int additionalCount = bulletItems.Count - 5;
                bulletItems = bulletItems.Take(5).ToList();
                bulletItems.Add(Localization.F("Changelog.AdditionalTechnicalAndQualityImprovements", additionalCount));
            }

            content.Children.Add(bulletList);

            card.Child = content;
            AttachCardHoverEffect(card);
            return card;
        }

    }
}
