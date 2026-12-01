// Licensed under the MIT license. See license.txt file in the project root for license information.

using Northwind.Client.Wire;
using Syncfusion.Maui.Toolkit.Expander;

namespace Northwind.Maui.Diagnostics;

internal sealed class WireView : ContentView
{
    internal WireView(WireLogViewModel model)
    {
        BindingContext = model;
        Button clear = SampleViews.BoundAction("Clear log", nameof(WireLogViewModel.ClearCommand));
        var count = new Label();
        count.SetBinding(Label.TextProperty, nameof(WireLogViewModel.CountText));
        var empty = new Label { Text = "No requests to display." };
        empty.SetBinding(IsVisibleProperty, nameof(WireLogViewModel.IsEmpty));
        var toolbar = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) } };
        toolbar.Add(SampleViews.Title("📡 Wire log", 18));
        toolbar.Add(clear, 1);

        var rows = new VerticalStackLayout { Spacing = 4, AutomationId = "WireList" };
        BindableLayout.SetItemTemplate(rows, new DataTemplate(CreateExpander));
        rows.SetBinding(BindableLayout.ItemsSourceProperty, nameof(WireLogViewModel.Entries));
        var layout = new Grid
        {
            Padding = 12,
            RowSpacing = 8,
            RowDefinitions = { new(GridLength.Auto), new(GridLength.Auto), new(GridLength.Star) },
        };
        layout.Add(toolbar);
        layout.Add(count, 0, 1);
        layout.Add(new ScrollView
        {
            Content = new VerticalStackLayout { Children = { empty, rows } },
        }, 0, 2);
        Content = layout;
    }

    private static SfExpander CreateExpander()
    {
        var sequence = new Label { VerticalTextAlignment = TextAlignment.Center };
        var operation = new Label { VerticalTextAlignment = TextAlignment.Center };
        var duration = new Label { VerticalTextAlignment = TextAlignment.Center };
        var header = new Grid
        {
            Padding = new Thickness(6),
            ColumnSpacing = 6,
            ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) },
        };
        header.Add(sequence);
        header.Add(operation, 1);
        header.Add(duration, 2);

        var details = new ContentView();
        var expander = new SfExpander
        {
            Header = header,
            Content = details,
            AnimationEasing = ExpanderAnimationEasing.None,
        };
        expander.BindingContextChanged += (_, _) =>
        {
            if (expander.BindingContext is WireEntry entry)
            {
                sequence.Text = $"#{entry.Sequence}";
                operation.Text = $"{entry.OperationIcon} {entry.Operation}{(entry.Fault is null ? "" : " ⚠️")}";
                duration.Text = $"{entry.Duration.TotalMilliseconds:F0} ms";
                string fault = entry.Fault is null ? "" : ", fault";
                SemanticProperties.SetDescription(header, $"{sequence.Text}, {entry.Operation}, {duration.Text}{fault}");
            }
        };
        expander.Expanding += (_, _) =>
        {
            if (details.Content is null && expander.BindingContext is WireEntry entry)
            {
                details.Content = CreateDetails(entry);
            }
        };
        return expander;
    }

    private static View CreateDetails(WireEntry entry)
    {
        var body = new VerticalStackLayout { Spacing = 6, Padding = 8 };
        body.Add(new Label { Text = $"{entry.RequestBytes:N0} B out · {entry.ResponseBytes:N0} B in" });
        if (entry.Fault is { } fault)
        {
            body.Add(new Label { Text = fault });
        }

        AddPayload("Request", entry.RequestPayload);
        if (entry.ResponsePayload.Length > 0)
        {
            AddPayload("Response", entry.ResponsePayload);
        }

        return body;

        void AddPayload(string title, string payload)
        {
            body.Add(new Label { Text = title, FontAttributes = FontAttributes.Bold });
            var editor = new Editor
            {
                Text = payload, IsReadOnly = true, FontFamily = "Consolas",
                AutoSize = EditorAutoSizeOption.Disabled, HeightRequest = 132,
            };
            SemanticProperties.SetDescription(editor, $"{title} payload");
            body.Add(editor);
        }
    }
}
