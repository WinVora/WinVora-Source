using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using ToolkitControls = CommunityToolkit.WinUI.Controls;

namespace WinVora
{
    public sealed partial class MainWindow
    {
        // So viele Karten passen auch auf einen großen Bildschirm. Der Rest folgt in
        // kleinen Schritten, damit Klicks und Scrollen dazwischen drankommen.
        private const int FirstUninstallCards = 16;
        private const int UninstallCardsPerStep = 6;

        private sealed record UninstallRow(
            string Key, InstalledProgram Program, CheckBox Selection, Button Button, ToolkitControls.SettingsCard Card);

        // Die Karten bleiben beim Verlassen der Seite erhalten und stehen beim nächsten
        // Öffnen sofort da. In UninstallPanel liegen sie in derselben Reihenfolge ganz vorn.
        private readonly List<UninstallRow> _uninstallRows = new();
        private string _uninstallListLanguage = "";
        private int _uninstallRenderVersion;

        private async Task LoadInstalledPrograms()
        {
            if (!_uninstallOperations.TryBeginLoad()) return;
            var timer = Stopwatch.StartNew();
            if (_uninstallListLanguage != Localization.CurrentLanguage) ClearUninstallList();
            UninstallSearchBox.Text = "";
            bool keptCards = _uninstallRows.Count > 0;
            if (keptCards)
            {
                ApplyUninstallFilter();
            }
            else
            {
                UninstallPanel.Children.Clear();
                UninstallPanel.Children.Add(LoadingStateUiBuilder.Create(RootGrid.Resources, 4, FullMotion));
            }
            UpdateUninstallSelectionAction();

            UninstallRefreshButton.IsEnabled = false;
            UpdatesLoadingRing.Visibility = Visibility.Visible;
            UpdatesLoadingRing.IsActive = true;

            List<ProgramListRow> rows;
            try
            {
                (_installedPrograms, rows) = await Task.Run(() =>
                {
                    var programs = InstalledProgramsService.GetInstalledPrograms(resolveIcons: false);
                    return (programs, ProgramListRows.Create(programs));
                });
                _viewState.RetainPrograms(_installedPrograms.Select(InstalledProgramsService.BuildProgramIdentity)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase));
            }
            catch (Exception ex)
            {
                Logger.LogError("LoadInstalledPrograms", ex);
                ClearUninstallList();
                UninstallPanel.Children.Add(new TextBlock
                {
                    Text = Localization.F("Uninstall.LoadError", ex.Message),
                    Foreground = (SolidColorBrush)RootGrid.Resources["AppErrorBrush"]
                });
                return;
            }
            finally
            {
                _uninstallOperations.CompleteLoad();
                UpdatesLoadingRing.IsActive = false;
                UpdatesLoadingRing.Visibility = Visibility.Collapsed;
                UninstallRefreshButton.IsEnabled = true;
            }

            await ShowUninstallRowsAsync(rows);
            Logger.Log($"Programmliste mit {rows.Count} Einträgen nach {timer.ElapsedMilliseconds} ms vollständig" +
                (keptCards ? ", vorhandene Karten weiterverwendet." : "."));
        }

        private void ClearUninstallList()
        {
            _uninstallRenderVersion++;
            UninstallPanel.Children.Clear();
            _uninstallRows.Clear();
            _uninstallIconCards.Clear();
            _loadedUninstallIcons.Clear();
            _uninstallNoResultsText = null;
        }

        // Gleicht die Karten mit der neuen Liste ab, statt alles neu aufzubauen.
        private async Task ShowUninstallRowsAsync(List<ProgramListRow> rows)
        {
            if (_uninstallListLanguage != Localization.CurrentLanguage) ClearUninstallList();
            _uninstallListLanguage = Localization.CurrentLanguage;
            int version = ++_uninstallRenderVersion;

            var wanted = rows.Select(row => row.Key).ToHashSet(StringComparer.Ordinal);
            for (int index = _uninstallRows.Count - 1; index >= 0; index--)
                if (!wanted.Contains(_uninstallRows[index].Key)) RemoveUninstallRow(index);
            if (_uninstallRows.Count == 0) ClearUninstallListExtras();

            if (rows.Count == 0)
            {
                UninstallPanel.Children.Add(new TextBlock
                {
                    Text = Localization.T("Uninstall.Empty"),
                    Foreground = (SolidColorBrush)RootGrid.Resources["AppMutedForegroundBrush"]
                });
                ApplyUninstallFilter();
                UpdateUninstallSelectionAction();
                return;
            }

            if (_uninstallNoResultsText == null)
            {
                _uninstallNoResultsText = MakeEmptyState("\uE721",
                    Localization.T("Search.NoPrograms"), Localization.T("Search.TryOther"));
                _uninstallNoResultsText.Visibility = Visibility.Collapsed;
                UninstallPanel.Children.Add(_uninstallNoResultsText);
            }

            int created = 0;
            for (int index = 0; index < rows.Count; index++)
            {
                if (index < _uninstallRows.Count && _uninstallRows[index].Key == rows[index].Key) continue;
                int existing = _uninstallRows.FindIndex(row => row.Key == rows[index].Key);
                if (existing >= 0)
                {
                    UninstallRow moved = _uninstallRows[existing];
                    _uninstallRows.RemoveAt(existing);
                    _uninstallRows.Insert(index, moved);
                    UninstallPanel.Children.Move((uint)existing, (uint)index);
                    continue;
                }

                UninstallRow added = MakeUninstallRow(rows[index]);
                added.Card.Visibility = MatchesUninstallFilter(added.Program) ? Visibility.Visible : Visibility.Collapsed;
                _uninstallRows.Insert(index, added);
                UninstallPanel.Children.Insert(index, added.Card);
                _uninstallIconCards[added.Card] = added.Program;
                // Nur die ersten sichtbaren Karten sofort bebildern. Weitere
                // Icons werden beim Scrollen oder bei einer Suche nachgeladen.
                if (index < FirstUninstallCards) LoadUninstallIconOnDemand(added.Card, added.Program);

                created++;
                if (created < FirstUninstallCards || (created - FirstUninstallCards) % UninstallCardsPerStep != 0) continue;
                if (created == FirstUninstallCards) ApplyUninstallFilter();
                await WaitForIdleUiAsync();
                // Inzwischen kann eine neuere Liste oder eine andere Sprache gelten.
                if (version != _uninstallRenderVersion) return;
            }

            ApplyUninstallFilter();
            // Eine wiederhergestellte Auswahl muss auch die Sammelaktion freischalten.
            UpdateUninstallSelectionAction();
            if (_currentPageKey == "Uninstall") LoadVisibleUninstallIcons();
        }

        private void ClearUninstallListExtras()
        {
            UninstallPanel.Children.Clear();
            _uninstallNoResultsText = null;
        }

        private void RemoveUninstallRow(int index)
        {
            UninstallRow row = _uninstallRows[index];
            _uninstallRows.RemoveAt(index);
            UninstallPanel.Children.RemoveAt(index);
            _uninstallIconCards.Remove(row.Card);
            _loadedUninstallIcons.Remove(row.Card);
        }

        private Task WaitForIdleUiAsync()
        {
            var done = new TaskCompletionSource();
            if (!DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => done.SetResult())) done.SetResult();
            return done.Task;
        }

        private bool MatchesUninstallFilter(InstalledProgram program)
        {
            string query = UninstallSearchBox.Text?.Trim() ?? "";
            return query.Length == 0 || program.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase);
        }

        private void ApplyUninstallFilter()
        {
            bool filtered = !string.IsNullOrWhiteSpace(UninstallSearchBox.Text);
            UninstallClearSearchButton.Visibility = filtered ? Visibility.Visible : Visibility.Collapsed;
            int visibleCount = 0;
            foreach (UninstallRow row in _uninstallRows)
            {
                bool visible = MatchesUninstallFilter(row.Program);
                row.Card.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
                if (!visible) continue;
                visibleCount++;
                if (filtered) LoadUninstallIconOnDemand(row.Card, row.Program);
            }
            ListGroup.Refresh(UninstallPanel);

            if (_uninstallNoResultsText != null)
                _uninstallNoResultsText.Visibility = visibleCount == 0 && filtered ? Visibility.Visible : Visibility.Collapsed;

            // Die Liste kann auch fertig werden, wenn längst eine andere Seite offen ist.
            if (_currentPageKey != "Uninstall") return;
            PageSubtitle.Text = filtered
                ? Localization.F("Uninstall.ProgramsShown", visibleCount, _installedPrograms.Count)
                : Localization.F(_installedPrograms.Count == 1 ? "Uninstall.OneProgramFound" : "Uninstall.ProgramsFound", _installedPrograms.Count);
        }
    }
}
