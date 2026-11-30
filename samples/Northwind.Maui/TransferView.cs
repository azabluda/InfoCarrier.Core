// Licensed under the MIT license. See license.txt file in the project root for license information.

namespace Northwind.Maui;

internal sealed class TransferView : ContentView
{
    internal TransferView(TransferViewModel model)
    {
        var target = new Picker { Title = "Choose a customer", AutomationId = "TransferCustomer",
            ItemDisplayBinding = new Binding(nameof(CustomerOption.Company)) };
        var forceFailure = new CheckBox { AutomationId = "ForceTransferFailure" };
        SemanticProperties.SetDescription(forceFailure, "Force a failure part-way");
        Button transfer = SampleViews.Action("Transfer order");
        transfer.Clicked += async (_, _) =>
        {
            if (target.SelectedItem is CustomerOption customer)
            {
                await model.TransferAsync(customer, forceFailure.IsChecked);
            }
        };
        target.SelectedIndexChanged += (_, _) => transfer.IsEnabled = !model.Busy && target.SelectedIndex >= 0;
        var customerId = new Label();
        customerId.SetBinding(Label.TextProperty, nameof(model.CustomerId), stringFormat: "Order 1 customer: {0}");
        var stock = new Label();
        stock.SetBinding(Label.TextProperty, nameof(model.Stock), stringFormat: "Chai units in stock: {0}");
        model.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(model.Customers))
            {
                target.ItemsSource = model.Customers.ToList();
                target.SelectedItem = model.Customers.FirstOrDefault(customer => customer.Id == "ANATR");
            }

            target.IsEnabled = forceFailure.IsEnabled = !model.Busy;
            transfer.IsEnabled = !model.Busy && target.SelectedIndex >= 0;
        };
        transfer.IsEnabled = false;
        var body = new VerticalStackLayout
        {
            Spacing = 10,
            Children =
            {
                new Label { Text = "Move order 1 to" }, target,
                new HorizontalStackLayout
                {
                    Spacing = 6,
                    Children = { forceFailure, new Label { Text = "Force a failure part-way", VerticalTextAlignment = TextAlignment.Center } },
                },
                transfer, SampleViews.Title("Stored values", 18), customerId, stock,
            },
        };
        Content = SampleViews.Pane("🔄 Transfer", "Move order 1 and reduce stock in one transaction.", model,
            new ScrollView { Content = body });
    }
}
