using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using MetroDiagram.Core.Models;
using MetroDiagram.Rendering;

namespace MetroDiagram.Viewer;

/// <summary>One line of the station-name list: a stop, and the name being typed for it.</summary>
public sealed class StationNameRow : INotifyPropertyChanged
{
    private readonly string _originalFormat;
    private readonly string _lines;
    private string _text;
    private string _savedName;

    public StationNameRow(StationNameEntry entry, string originalFormat)
    {
        StationId = entry.StationId;
        ExportedName = entry.ExportedName;
        NeedsName = entry.NeedsName;
        _originalFormat = originalFormat;
        _lines = string.Join(" · ", entry.Lines);
        _savedName = entry.CustomName ?? string.Empty;
        _text = _savedName;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string StationId { get; }

    public string ExportedName { get; }

    public bool NeedsName { get; }

    public string Text
    {
        get => _text;
        set
        {
            _text = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Text)));
        }
    }

    public string SavedName
    {
        get => _savedName;
        set
        {
            _savedName = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Caption)));
        }
    }

    public bool IsUnsaved => !string.Equals(_text.Trim(), _savedName, StringComparison.Ordinal);

    /// <summary>Lines served; and once renamed, the name it replaces, which the box no longer shows.</summary>
    public string Caption => _savedName.Length == 0
        ? _lines
        : string.Join(
            " · ",
            new[] { string.Format(CultureInfo.CurrentCulture, _originalFormat, ExportedName), _lines }
                .Where(part => part.Length > 0));
}

public partial class MainWindow
{
    // Rows stay where they are once listed, named or not: a list that closed up
    // under the cursor would lose the player's place every time they named one.
    private List<StationNameRow> _stationNameRows = [];
    private bool _stationNamesPanelOpen;
    private string? _highlightedStationNameId;

    private void StationNames_Click(object sender, RoutedEventArgs e)
    {
        if (_document is null)
        {
            return;
        }

        SetStationNamesPanelOpen(!_stationNamesPanelOpen);
    }

    private void CloseStationNames_Click(object sender, RoutedEventArgs e)
    {
        SetStationNamesPanelOpen(false);
    }

    private void StationNamesFilter_Changed(object sender, RoutedEventArgs e)
    {
        if (_uiReady && !_suppressUiEvents)
        {
            RefreshStationNames();
        }
    }

    private void SetStationNamesPanelOpen(bool open)
    {
        _stationNamesPanelOpen = open;
        _highlightedStationNameId = null;
        if (open)
        {
            // Clicking a station picks it for naming here and grabs it for
            // dragging there, so only one of the two can own the map.
            _mapElementsPanelOpen = false;
            _suppressUiEvents = true;
            try
            {
                ManualEditCheckBox.IsChecked = false;
                StationNamesFilterCheckBox.IsChecked = CountUnnamedStations() > 0;
            }
            finally
            {
                _suppressUiEvents = false;
            }
        }

        UpdateManualEditButtons();
        RefreshStationNames();
        if (!string.IsNullOrWhiteSpace(_currentSvg))
        {
            WritePreviewHtml(_currentSvg);
        }

        if (open && _stationNameRows.Count > 0)
        {
            FocusStationNameRow(_stationNameRows[0]);
        }
    }

    /// <summary>Rebuilds the list from the document and the saved names.</summary>
    private void RefreshStationNames()
    {
        StationNamesPanel.Visibility = _stationNamesPanelOpen && _document is not null
            ? Visibility.Visible
            : Visibility.Collapsed;
        StationNamesButton.IsEnabled = _document is not null;
        UpdateStationNamesProgress();
        if (!_stationNamesPanelOpen || _document is null)
        {
            _stationNameRows = [];
            StationNamesItems.ItemsSource = _stationNameRows;
            return;
        }

        string? focusedId = (Keyboard.FocusedElement as FrameworkElement)?.DataContext is StationNameRow focused
            ? focused.StationId
            : null;
        bool onlyUnnamed = StationNamesFilterCheckBox.IsChecked == true;
        string originalFormat = T("StationNameOriginal");
        _stationNameRows = StationNames.List(_document, _layoutOverrides)
            .Where(entry => !onlyUnnamed || (entry.NeedsName && entry.CustomName is null))
            .Select(entry => new StationNameRow(entry, originalFormat))
            .ToList();
        StationNamesItems.ItemsSource = _stationNameRows;
        if (_stationNameRows.FirstOrDefault(row => row.StationId == focusedId) is { } sameRow)
        {
            FocusStationNameRow(sameRow);
        }
    }

    private int CountUnnamedStations()
    {
        return _document is null
            ? 0
            : StationNames.List(_document, _layoutOverrides).Count(entry => entry.NeedsName && entry.CustomName is null);
    }

    private void UpdateStationNamesProgress()
    {
        int unnamed = CountUnnamedStations();
        StationNamesButton.Content = unnamed > 0
            ? string.Format(CultureInfo.CurrentCulture, T("StationNamesCount"), unnamed)
            : T("StationNames");
        StationNamesProgressTextBlock.Text = unnamed > 0
            ? string.Format(CultureInfo.CurrentCulture, T("StationNamesProgress"), unnamed)
            : T("StationNamesDone");
    }

    private void SaveStationName(StationNameRow row)
    {
        if (_document is null || !row.IsUnsaved)
        {
            return;
        }

        string? snapshot = SerializeOverridesSnapshot(_layoutOverrides);
        _layoutOverrides ??= new LayoutOverrideDocument();
        if (!StationNames.Set(_layoutOverrides, _document.Network?.Stations ?? [], row.StationId, row.Text))
        {
            return;
        }

        try
        {
            SaveOrDeleteLayoutOverrides();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Nothing reached the disk, so nothing may look saved: the row keeps
            // its text and stays unsaved, and leaving it again retries.
            _layoutOverrides = DeserializeOverridesSnapshot(snapshot);
            SetError(string.Format(CultureInfo.CurrentCulture, T("OverridesSaveFailed"), ex.Message));
            return;
        }

        PushUndoSnapshotState(snapshot);
        row.SavedName = row.Text.Trim();
        UpdateStationNamesProgress();
        ClearError();
        MarkPreviewDirty();
        RenderPreview();
        SetStatus(row.SavedName.Length > 0
            ? string.Format(CultureInfo.CurrentCulture, T("StationNameSaved"), row.SavedName)
            : string.Format(CultureInfo.CurrentCulture, T("StationNameCleared"), row.ExportedName));
    }

    private void StationNameTextBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is TextBox { DataContext: StationNameRow row } textBox)
        {
            textBox.SelectAll();
            HighlightStationOnMap(row.StationId);
        }
    }

    private void StationNameTextBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is TextBox { DataContext: StationNameRow row })
        {
            SaveStationName(row);
        }
    }

    // An IME confirming its candidate reports Key.ImeProcessed, not Key.Enter, so
    // typing Chinese does not jump to the next station halfway through a name.
    private void StationNameTextBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox { DataContext: StationNameRow row } textBox)
        {
            return;
        }

        int step = e.Key switch
        {
            Key.Enter => (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? -1 : 1,
            Key.Down => 1,
            Key.Up => -1,
            _ => 0
        };
        if (step != 0)
        {
            e.Handled = true;
            int next = _stationNameRows.IndexOf(row) + step;
            if (next >= 0 && next < _stationNameRows.Count)
            {
                FocusStationNameRow(_stationNameRows[next]);
            }
            else
            {
                SaveStationName(row);
            }
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            row.Text = row.SavedName;
            textBox.SelectAll();
        }
    }

    /// <summary>The station was clicked on the map: bring up its row, wherever it is.</summary>
    private void PickStationForNaming(string stationId)
    {
        if (!_stationNamesPanelOpen)
        {
            return;
        }

        if (_stationNameRows.All(row => row.StationId != stationId))
        {
            // Hidden by the filter because it already has a name.
            _suppressUiEvents = true;
            StationNamesFilterCheckBox.IsChecked = false;
            _suppressUiEvents = false;
            RefreshStationNames();
        }

        if (_stationNameRows.FirstOrDefault(row => row.StationId == stationId) is { } picked)
        {
            FocusStationNameRow(picked);
        }
    }

    private void FocusStationNameRow(StationNameRow row)
    {
        // Deferred so a freshly assigned list has its text boxes, and so a click
        // on the map has finished handing focus to the browser before we take it.
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            StationNamesItems.UpdateLayout();
            if (StationNamesItems.ItemContainerGenerator.ContainerFromItem(row) is FrameworkElement container
                && FindTextBox(container) is { } textBox)
            {
                textBox.Focus();
                // With its neighbours, so the row is never cut off at the edge.
                container.BringIntoView(new Rect(0, -container.ActualHeight, container.ActualWidth, container.ActualHeight * 3));
            }
        });
    }

    private static TextBox? FindTextBox(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);
            if ((child as TextBox ?? FindTextBox(child)) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    private void HighlightStationOnMap(string stationId)
    {
        _highlightedStationNameId = stationId;
        if (_previewBrowserReady && PreviewBrowser.CoreWebView2 is not null)
        {
            _ = PreviewBrowser.CoreWebView2.ExecuteScriptAsync(
                $"window.highlightStation && window.highlightStation({JsonSerializer.Serialize(stationId)})");
        }
    }

    private static string BuildStationNamingScript(string? highlightedStationId)
    {
        return """
              <style>
                circle.station[data-station-id], text.station-label[data-station-id] { cursor: pointer; }
              </style>
              <script>
                (function () {
                  var ring = null;
                  function stations() {
                    return Array.prototype.slice.call(document.querySelectorAll('circle.station[data-station-id]'));
                  }
                  function centre(circle) {
                    var box = circle.getBoundingClientRect();
                    return { x: box.left + box.width / 2, y: box.top + box.height / 2 };
                  }
                  window.highlightStation = function (stationId) {
                    if (ring) { ring.remove(); ring = null; }
                    var circle = stations().find(function (c) { return c.getAttribute('data-station-id') === stationId; });
                    if (!circle) { return; }
                    var svg = circle.ownerSVGElement;
                    var matrix = svg.getScreenCTM();
                    var scale = matrix ? matrix.a : 1;
                    ring = document.createElementNS('http://www.w3.org/2000/svg', 'circle');
                    ring.setAttribute('cx', circle.getAttribute('cx'));
                    ring.setAttribute('cy', circle.getAttribute('cy'));
                    ring.setAttribute('r', Math.max(parseFloat(circle.getAttribute('r')) * 1.9, 13 / scale));
                    ring.setAttribute('fill', 'rgba(23, 169, 121, 0.22)');
                    ring.setAttribute('stroke', '#0E7C58');
                    ring.setAttribute('stroke-width', '3');
                    ring.setAttribute('vector-effect', 'non-scaling-stroke');
                    ring.setAttribute('pointer-events', 'none');
                    svg.appendChild(ring);
                    var at = centre(ring);
                    if (at.x < 40 || at.y < 40 || at.x > window.innerWidth - 40 || at.y > window.innerHeight - 40) {
                      window.scrollBy(at.x - window.innerWidth / 2, at.y - window.innerHeight / 2);
                    }
                  };
                  // A fitted poster draws a station a few pixels wide, so take the
                  // nearest one to the click rather than demanding a direct hit.
                  document.addEventListener('click', function (event) {
                    var label = event.target.closest ? event.target.closest('text.station-label[data-station-id]') : null;
                    var id = label ? label.getAttribute('data-station-id') : null;
                    var best = 20;
                    if (!id) {
                      stations().forEach(function (circle) {
                        var at = centre(circle);
                        var distance = Math.hypot(at.x - event.clientX, at.y - event.clientY);
                        if (distance < best) { best = distance; id = circle.getAttribute('data-station-id'); }
                      });
                    }
                    if (id) { window.chrome.webview.postMessage({ type: 'stationPickedForNaming', stationId: id }); }
                  });
                  window.addEventListener('load', function () {
                    window.setTimeout(function () { window.highlightStation(__STATION__); }, 30);
                  });
                }());
              </script>
            """.Replace("__STATION__", JsonSerializer.Serialize(highlightedStationId), StringComparison.Ordinal);
    }
}
