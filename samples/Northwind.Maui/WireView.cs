// Licensed under the MIT license. See license.txt file in the project root for license information.

using System.Collections.ObjectModel;
using Northwind.Client.Wire;

namespace Northwind.Maui;

internal sealed class WireView : ContentView
{
    private readonly WireLog _log;
    private sealed record WireRow(WireEntry Entry)
    {
        public string Sequence => $"#{Entry.Sequence}";
        public string Operation => $"{Entry.OperationIcon} {Entry.Operation}{(Entry.Fault is null ? "" : " ⚠️")}";
        public string Duration => $"{Entry.Duration.TotalMilliseconds:F0} ms";
        public override string ToString() => $"{Sequence}, {Entry.Operation}, {Duration}{(Entry.Fault is null ? "" : ", fault")}";
    }

    private readonly ObservableCollection<WireRow> _entries = [];
    private readonly Label _count = new();
    private readonly Grid _layout = new();
    private readonly Grid _inspector = new();
    private readonly Editor _request = new() { IsReadOnly = true, AutomationId = "WireRequest" };
    private readonly Editor _response = new() { IsReadOnly = true, AutomationId = "WireResponse" };
    private readonly Label _metadata = new();
    private readonly CollectionView _list;
    private bool _detached;

    internal WireView(WireLog log)
    {
        _log = log;
        Button clear = SampleViews.Action("Clear log");
        clear.Clicked += (_, _) => _log.Clear();
        var toolbar = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
        toolbar.Add(SampleViews.Title("📡 Wire log", 18));
        toolbar.Add(clear, 1);

        _list = new CollectionView
        {
            ItemsSource = _entries,
            SelectionMode = SelectionMode.Single,
            AutomationId = "WireList",
            EmptyView = new Label { Text = "No requests to display." },
            ItemTemplate = new DataTemplate(CreateRow),
        };
        _list.SelectionChanged += (_, args) => Inspect((args.CurrentSelection.FirstOrDefault() as WireRow)?.Entry);

        Button close = SampleViews.Action("Close details");
        close.Clicked += (_, _) => _list.SelectedItem = null;
        _inspector.RowSpacing = 4;
        _inspector.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        _inspector.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        _inspector.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        _inspector.RowDefinitions.Add(new RowDefinition(GridLength.Star));
        _inspector.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        _inspector.RowDefinitions.Add(new RowDefinition(GridLength.Star));
        _inspector.Add(close);
        _inspector.Add(_metadata, 0, 1);
        _inspector.Add(new Label { Text = "Request" }, 0, 2);
        _inspector.Add(_request, 0, 3);
        _inspector.Add(new Label { Text = "Response" }, 0, 4);
        _inspector.Add(_response, 0, 5);
        SemanticProperties.SetDescription(_request, "Request payload");
        SemanticProperties.SetDescription(_response, "Response payload");
        _inspector.IsVisible = false;

        _layout.Padding = 12;
        _layout.RowSpacing = 8;
        _layout.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        _layout.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        _layout.RowDefinitions.Add(new RowDefinition(GridLength.Star));
        _layout.RowDefinitions.Add(new RowDefinition(0));
        _layout.Add(toolbar);
        _layout.Add(_count, 0, 1);
        _layout.Add(_list, 0, 2);
        _layout.Add(_inspector, 0, 3);
        Content = _layout;
        _log.Changed += OnLogChanged;
        Refresh();
    }

    private static Grid CreateRow()
    {
        var sequence = new Label();
        sequence.SetBinding(Label.TextProperty, nameof(WireRow.Sequence));
        var operation = new Label();
        operation.SetBinding(Label.TextProperty, nameof(WireRow.Operation));
        var duration = new Label();
        duration.SetBinding(Label.TextProperty, nameof(WireRow.Duration));
        var row = new Grid
        {
            Padding = new Thickness(6),
            ColumnSpacing = 6,
            ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) },
        };
        row.Add(sequence);
        row.Add(operation, 1);
        row.Add(duration, 2);
        return row;
    }

    private void Inspect(WireEntry? entry)
    {
        _inspector.IsVisible = entry is not null;
        _layout.RowDefinitions[3].Height = entry is null ? new GridLength(0) : new GridLength(1.7, GridUnitType.Star);
        _metadata.Text = entry is null ? null : $"{entry.RequestBytes:N0} B out · {entry.ResponseBytes:N0} B in"
            + (entry.Fault is null ? "" : $"\n{entry.Fault}");
        _request.Text = entry?.RequestPayload;
        _response.Text = entry?.ResponsePayload;
    }

    internal void Detach()
    {
        _detached = true;
        _log.Changed -= OnLogChanged;
    }

    private void OnLogChanged() => Dispatcher.Dispatch(() =>
    {
        if (!_detached)
        {
            Refresh();
        }
    });

    private void Refresh()
    {
        int count = _log.Sequence;
        _count.Text = $"{count} round trip{(count == 1 ? "" : "s")}";
        IReadOnlyList<WireEntry> current = _log.Entries;
        while (_entries.Count > 0 && (current.Count == 0 || _entries[^1].Entry.Sequence < current[^1].Sequence))
        {
            _entries.RemoveAt(_entries.Count - 1);
        }

        for (int i = 0; i < current.Count; i++)
        {
            if (i == _entries.Count || _entries[i].Entry.Sequence != current[i].Sequence)
            {
                _entries.Insert(i, new WireRow(current[i]));
            }
        }
    }
}
