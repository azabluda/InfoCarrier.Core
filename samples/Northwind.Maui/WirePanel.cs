// Licensed under the MIT license. See license.txt file in the project root for license information.

using Northwind.Client.Wire;

namespace Northwind.Maui;

internal sealed class WirePanel : ContentView
{
    private readonly WireLog _log;
    private readonly Label _count = NorthwindUi.Text(size: 12, muted: true);
    private readonly VerticalStackLayout _entries = new() { Padding = 12, Spacing = 6 };
    private readonly HashSet<int> _expanded = [];
    private readonly Dictionary<int, Border> _cards = [];
    private bool _detached;

    internal WirePanel(WireLog log)
    {
        _log = log;
        NorthwindUi.Surface(this);
        AutomationId = "WirePanel";
        Button clear = NorthwindUi.Action("Clear log");
        clear.Clicked += (_, _) => _log.Clear();
        var legend = new VerticalStackLayout
        {
            Spacing = 3,
            Children = { NorthwindUi.Text("📡 Wire log", 18, bold: true), _count },
        };
        var toolbar = new Grid
        {
            Padding = new Thickness(12, 14),
            ColumnSpacing = 6,
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
        };
        toolbar.Add(legend, 0, 0);
        toolbar.Add(clear, 1, 0);
        var layout = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Star),
            },
        };
        layout.Add(toolbar, 0, 0);
        layout.Add(NorthwindUi.Divider(), 0, 1);
        layout.Add(new ScrollView { Content = _entries }, 0, 2);
        Content = layout;

        _log.Changed += OnLogChanged;
        Refresh();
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
        IReadOnlyList<WireEntry> entries = _log.Entries;
        var visible = entries.Select(entry => entry.Sequence).ToHashSet();
        _expanded.IntersectWith(visible);
        foreach (int obsolete in _cards.Keys.Where(id => !visible.Contains(id)).ToArray())
        {
            _entries.Remove(_cards[obsolete]);
            _cards.Remove(obsolete);
        }

        if (entries.Count == 0)
        {
            _entries.Clear();
            _entries.Add(NorthwindUi.Text("No requests to display.", muted: true));
            return;
        }

        if (_cards.Count == 0)
        {
            _entries.Clear();
        }

        for (int i = 0; i < entries.Count; i++)
        {
            WireEntry entry = entries[i];
            if (!_cards.ContainsKey(entry.Sequence))
            {
                Border card = CreateCard(entry);
                _cards.Add(entry.Sequence, card);
                _entries.Insert(i, card);
            }
        }
    }

    private Border CreateCard(WireEntry entry)
    {
        string sequence = $"#{entry.Sequence}";
        string duration = $"{entry.Duration.TotalMilliseconds:F0} ms";
        string fault = entry.Fault is null ? "" : " · ⚠️ Fault";
        Button expand = NorthwindUi.OverlayAction($"Wire{entry.Sequence}");
        SemanticProperties.SetDescription(expand, $"{sequence}, {entry.Operation}{fault}, {duration}");
        var summary = new Grid
        {
            Padding = new Thickness(10, 7),
            MinimumHeightRequest = 34,
            ColumnSpacing = 8,
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto),
            },
        };
        summary.Add(NorthwindUi.Text(sequence, 12, muted: true), 0, 0);
        summary.Add(NorthwindUi.Text($"{entry.OperationIcon} {entry.Operation}{fault}", 13), 1, 0);
        summary.Add(NorthwindUi.Text(duration, 12, muted: true), 2, 0);
        var header = new Grid { Children = { summary, expand } };
        var body = new VerticalStackLayout { Spacing = 7, Padding = new Thickness(8) };
        var card = new VerticalStackLayout { Children = { header, body } };
        expand.Clicked += (_, _) =>
        {
            if (!_expanded.Add(entry.Sequence))
            {
                _expanded.Remove(entry.Sequence);
            }

            Update();
        };
        Update();
        return NorthwindUi.Card(card);

        void Update()
        {
            body.Clear();
            body.IsVisible = _expanded.Contains(entry.Sequence);
            if (!body.IsVisible)
            {
                return;
            }

            body.Add(NorthwindUi.Text($"{entry.RequestBytes:N0} B out · {entry.ResponseBytes:N0} B in", muted: true));
            if (entry.Fault is { } message)
            {
                body.Add(NorthwindUi.Text(message));
            }

            AddPayload(body, "Request", entry.RequestPayload);
            if (entry.ResponsePayload.Length > 0)
            {
                AddPayload(body, "Response", entry.ResponsePayload);
            }
        }
    }

    private static void AddPayload(VerticalStackLayout body, string title, string payload)
    {
        body.Add(NorthwindUi.Text(title, 12, bold: true));
        var editor = new Editor
        {
            Text = payload,
            IsReadOnly = true,
            FontFamily = "Consolas",
            FontSize = 11,
            HeightRequest = 170,
        };
        SemanticProperties.SetDescription(editor, $"{title} payload");
        body.Add(editor);
    }
}
