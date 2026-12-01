// Licensed under the MIT license. See license.txt file in the project root for license information.

using Syncfusion.Maui.Toolkit.NumericEntry;
using Syncfusion.Maui.Toolkit.NumericUpDown;

namespace Northwind.Maui.Orders;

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
        master.Add(SampleViews.Pager<OrderRow>(), 0, 1);
        ScrollView detail = CreateDetail();
        var columns = new Grid
        {
            ColumnSpacing = 16,
            ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star) },
        };
        columns.Add(master);
        columns.Add(detail, 1);
        Content = SampleViews.Pane("🧾 Order", "Select an order, load related data on demand, and save quantity edits together.", model, columns);
    }

    private static ScrollView CreateDetail()
    {
        Label heading = SampleViews.Title("Choose an order", 18);
        heading.SetBinding(Label.TextProperty, nameof(OrdersViewModel.Heading));
        var summary = new Label();
        summary.SetBinding(Label.TextProperty, nameof(OrdersViewModel.Summary));
        var customer = new Label();
        customer.SetBinding(Label.TextProperty, nameof(OrdersViewModel.Customer));
        Button loadCustomer = SampleViews.BoundAction("Load customer", nameof(OrdersViewModel.LoadCustomerCommand));
        loadCustomer.SetBinding(IsVisibleProperty, nameof(OrdersViewModel.ShowLoadCustomer));
        Button loadLines = SampleViews.BoundAction("Load lines", nameof(OrdersViewModel.LoadLinesCommand));
        loadLines.SetBinding(IsVisibleProperty, nameof(OrdersViewModel.ShowLoadLines));
        Button save = SampleViews.BoundAction("Save 0 changes", nameof(OrdersViewModel.SaveCommand), "SaveOrder");
        save.SetBinding(Button.TextProperty, nameof(OrdersViewModel.SaveText));
        save.SetBinding(IsVisibleProperty, nameof(OrdersViewModel.ShowSave));

        Label quantitiesHeading = SampleViews.Title("Line quantities", 16);
        quantitiesHeading.SetBinding(IsVisibleProperty, nameof(OrdersViewModel.HasLoadedLines));
        var empty = new Label { Text = "This order has no lines." };
        empty.SetBinding(IsVisibleProperty, nameof(OrdersViewModel.HasNoLines));
        var quantities = new VerticalStackLayout { Spacing = 6 };
        BindableLayout.SetItemTemplate(quantities, new DataTemplate(CreateQuantity));
        quantities.SetBinding(BindableLayout.ItemsSourceProperty, nameof(OrdersViewModel.Lines));
        quantities.SetBinding(IsEnabledProperty, nameof(OrdersViewModel.CanEditQuantities));
        var validation = new Label { Text = "Enter a whole number from zero for each quantity." };
        validation.SetBinding(IsVisibleProperty, nameof(OrdersViewModel.HasInvalidQuantities));

        var body = new VerticalStackLayout
        {
            Spacing = 8,
            Children = { heading, summary, customer, loadCustomer, loadLines, quantitiesHeading, empty, quantities, validation, save },
        };
        return new ScrollView { Content = body };
    }

    private static Grid CreateQuantity()
    {
        var quantity = new SfNumericUpDown
        {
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
        quantity.BindingContextChanged += (_, _) =>
        {
            if (quantity.BindingContext is OrderLine line)
            {
                quantity.AutomationId ??= $"Quantity{line.ProductId}";
                SemanticProperties.SetDescription(quantity, $"Quantity for product {line.ProductId}");
            }
        };
        quantity.SetBinding(SfNumericUpDown.ValueProperty, nameof(OrderLine.Value), BindingMode.TwoWay);
        var row = new Grid
        {
            ColumnSpacing = 6,
            ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) },
        };
        var product = new Label { VerticalTextAlignment = TextAlignment.Center };
        product.SetBinding(Label.TextProperty, nameof(OrderLine.Product));
        row.Add(product);
        row.Add(quantity, 1);
        return row;
    }
}
