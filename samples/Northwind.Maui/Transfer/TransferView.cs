// Licensed under the MIT license. See license.txt file in the project root for license information.

namespace Northwind.Maui.Transfer;

internal sealed class TransferView : ContentView
{
    internal TransferView(TransferViewModel model)
    {
        var target = new Picker { Title = "Choose a customer", AutomationId = "TransferCustomer",
            ItemDisplayBinding = new Binding(nameof(CustomerOption.Company)) };
        var forceFailure = new CheckBox { AutomationId = "ForceTransferFailure" };
        SemanticProperties.SetDescription(forceFailure, "Force a failure part-way");
        target.SetBinding(Picker.ItemsSourceProperty, nameof(TransferViewModel.Customers));
        target.SetBinding(Picker.SelectedItemProperty, nameof(TransferViewModel.SelectedCustomer), BindingMode.TwoWay);
        target.SetBinding(IsEnabledProperty, nameof(TransferViewModel.CanEditTransfer));
        forceFailure.SetBinding(CheckBox.IsCheckedProperty, nameof(TransferViewModel.ForceFailure), BindingMode.TwoWay);
        forceFailure.SetBinding(IsEnabledProperty, nameof(TransferViewModel.CanEditTransfer));
        Button transfer = SampleViews.BoundAction("Transfer order", nameof(TransferViewModel.TransferCommand));
        var customerId = new Label();
        customerId.SetBinding(Label.TextProperty, nameof(TransferViewModel.CustomerId), stringFormat: "Order 1 customer: {0}");
        var stock = new Label();
        stock.SetBinding(Label.TextProperty, nameof(TransferViewModel.Stock), stringFormat: "Chai units in stock: {0}");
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
