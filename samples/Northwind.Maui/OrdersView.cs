// Licensed under the MIT license. See license.txt file in the project root for license information.

using Syncfusion.Maui.Toolkit.NumericEntry;
using Syncfusion.Maui.Toolkit.NumericUpDown;

namespace Northwind.Maui;

internal sealed class OrdersView : ContentView
{
    internal OrdersView(OrdersViewModel model)
    {
        var master = new Grid
        {
            RowSpacing = 8,
            RowDefinitions = { new(GridLength.Star), new(GridLength.Auto) },
        };
        master.Add(new OrdersTable(model) { AutomationId = "OrdersGrid" });
        master.Add(SampleViews.Pager(model), 0, 1);
        ScrollView detail = CreateDetail(model);
        var columns = new Grid
        {
            ColumnSpacing = 16,
            ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star) },
        };
        columns.Add(master);
        columns.Add(detail, 1);
        Content = SampleViews.Pane("🧾 Order", "Select an order, load related data on demand, and save quantity edits together.", model, columns);
    }

    private static ScrollView CreateDetail(OrdersViewModel model)
    {
        Label heading = SampleViews.Title("Choose an order", 18);
        heading.SetBinding(Label.TextProperty, nameof(model.Heading));
        var summary = new Label();
        summary.SetBinding(Label.TextProperty, nameof(model.Summary));
        var customer = new Label();
        customer.SetBinding(Label.TextProperty, nameof(model.Customer));
        Button loadCustomer = SampleViews.Action("Load customer");
        Button loadLines = SampleViews.Action("Load lines");
        Button save = SampleViews.Action("Save 0 changes", "SaveOrder");
        loadCustomer.Clicked += async (_, _) => await model.LoadCustomerAsync();
        loadLines.Clicked += async (_, _) => await model.LoadLinesAsync();
        save.Clicked += async (_, _) => await model.SaveAsync();

        var quantities = new VerticalStackLayout { Spacing = 6 };
        var validation = new Label { Text = "Enter a whole number from zero for each quantity." };
        var body = new VerticalStackLayout
        {
            Spacing = 8,
            Children = { heading, summary, customer, loadCustomer, loadLines, quantities, validation, save },
        };

        void SyncControls()
        {
            loadCustomer.IsVisible = model.OrderId is not null && model.Customer is null;
            loadLines.IsVisible = model.OrderId is not null && model.Lines is null;
            loadCustomer.IsEnabled = loadLines.IsEnabled = quantities.IsEnabled = !model.Busy;
            save.IsVisible = model.Lines is { Count: > 0 };
            save.Text = $"Save {model.Pending} {(model.Pending == 1 ? "change" : "changes")}";
            save.IsEnabled = !model.Busy && model.Pending > 0 && !model.HasInvalidQuantities;
            validation.IsVisible = model.HasInvalidQuantities;
        }

        model.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(model.Lines))
            {
                quantities.Clear();
                if (model.Lines is { } lines)
                {
                    quantities.Add(SampleViews.Title("Line quantities", 16));
                    if (lines.Count == 0)
                    {
                        quantities.Add(new Label { Text = "This order has no lines." });
                    }

                    foreach (OrderLine line in lines)
                    {
                        quantities.Add(CreateQuantity(line));
                    }
                }
            }

            SyncControls();
        };
        SyncControls();
        return new ScrollView { Content = body };
    }

    private static Grid CreateQuantity(OrderLine line)
    {
        int productId = line.Detail.ProductId;
        var quantity = new SfNumericUpDown
        {
            AutomationId = $"Quantity{productId}",
            Minimum = 0,
            Maximum = int.MaxValue,
            MaximumNumberDecimalDigits = 0,
            CustomFormat = "0",
            SmallChange = 1,
            ValueChangeMode = ValueChangeMode.OnKeyFocus,
            UpDownPlacementMode = NumericUpDownPlacementMode.InlineVertical,
            WidthRequest = 132,
            HeightRequest = 38,
        };
        SemanticProperties.SetDescription(quantity, $"Quantity for product {productId}");
        quantity.SetBinding(SfNumericUpDown.ValueProperty, nameof(OrderLine.Value), BindingMode.TwoWay);
        var row = new Grid
        {
            BindingContext = line,
            ColumnSpacing = 6,
            ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) },
        };
        row.Add(new Label { Text = line.Product, VerticalTextAlignment = TextAlignment.Center });
        row.Add(quantity, 1);
        return row;
    }
}
