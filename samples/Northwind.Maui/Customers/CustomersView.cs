// Licensed under the MIT license. See license.txt file in the project root for license information.

namespace Northwind.Maui.Customers;

internal sealed class CustomersView : ContentView
{
    internal CustomersView(CustomersViewModel model)
    {
        var content = new Grid
        {
            RowSpacing = 8,
            RowDefinitions = { new(GridLength.Star), new(GridLength.Auto) },
        };
        content.Add(new CustomersTable(model) { AutomationId = "CustomersGrid" });
        content.Add(SampleViews.Pager<CustomerRow>(), 0, 1);
        Content = SampleViews.Pane("👥 Customers", "Sort by a header or filter by company or country. The server returns one page at a time.", model, content);
    }
}
