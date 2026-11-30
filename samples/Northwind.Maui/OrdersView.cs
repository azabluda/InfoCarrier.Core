// Licensed under the MIT license. See license.txt file in the project root for license information.

namespace Northwind.Maui;

internal sealed class OrdersView : ContentView
{
    internal OrdersView(OrdersViewModel model)
    {
        double[] widths = [1, 2.4, 1.65];
        var list = new CollectionView
        {
            AutomationId = "OrdersList",
            SelectionMode = SelectionMode.Single,
            ItemsLayout = new LinearItemsLayout(ItemsLayoutOrientation.Vertical),
            ItemTemplate = new DataTemplate(() => SampleViews.TableRow(widths, null,
                new Binding(nameof(OrderRow.Id)), new Binding(nameof(OrderRow.Company)),
                new Binding(nameof(OrderRow.Placed), stringFormat: "{0:yyyy-MM-dd}"))),
        };

        bool synchronizing = false;
        void SyncSelection()
        {
            synchronizing = true;
            list.SelectedItem = model.Rows.FirstOrDefault(row => row.Id == model.OrderId);
            synchronizing = false;
        }

        list.SelectionChanged += async (_, args) =>
        {
            if (!synchronizing && args.CurrentSelection.FirstOrDefault() is OrderRow row)
            {
                await model.SelectAsync(row.Id);
                SyncSelection();
            }
        };
        model.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(model.OrderId) or nameof(model.Rows))
            {
                SyncSelection();
            }
        };

        Grid master = SampleViews.PagedList(model, list, ["Order", "Customer", "Placed"], widths);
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
        var entry = new Entry { Keyboard = Keyboard.Numeric, AutomationId = $"Quantity{productId}" };
        var stepper = new Stepper { Minimum = 0, Maximum = int.MaxValue, Increment = 1, AutomationId = $"QuantityStep{productId}" };
        SemanticProperties.SetDescription(entry, $"Quantity for product {productId}");
        SemanticProperties.SetDescription(stepper, $"Adjust quantity for product {productId}");
        entry.SetBinding(Entry.TextProperty, nameof(OrderLine.Text), BindingMode.TwoWay);
        stepper.SetBinding(Stepper.ValueProperty, nameof(OrderLine.StepValue), BindingMode.TwoWay);
        var row = new Grid
        {
            BindingContext = line,
            ColumnSpacing = 6,
            ColumnDefinitions = { new(GridLength.Star), new(66), new(GridLength.Auto) },
        };
        row.Add(new Label { Text = line.Product, VerticalTextAlignment = TextAlignment.Center });
        row.Add(entry, 1);
        row.Add(stepper, 2);
        return row;
    }
}
