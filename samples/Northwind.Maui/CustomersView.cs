// Licensed under the MIT license. See license.txt file in the project root for license information.

namespace Northwind.Maui;

internal sealed class CustomersView : ContentView
{
    internal CustomersView(CustomersViewModel model)
    {
        var company = new Entry { Placeholder = "Company contains", AutomationId = "CompanyFilter" };
        var country = new Entry { Placeholder = "Country contains", AutomationId = "CountryFilter" };
        Button apply = SampleViews.Action("Apply filters");
        Button clear = SampleViews.Action("Clear filters");
        apply.Clicked += async (_, _) => await model.FilterAsync(company.Text, country.Text);
        company.Completed += async (_, _) => await model.FilterAsync(company.Text, country.Text);
        country.Completed += async (_, _) => await model.FilterAsync(company.Text, country.Text);
        clear.Clicked += async (_, _) =>
        {
            company.Text = country.Text = "";
            await model.FilterAsync("", "");
        };
        var filters = new Grid
        {
            ColumnSpacing = 8,
            ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star), new(GridLength.Auto), new(GridLength.Auto) },
        };
        filters.Add(company);
        filters.Add(country, 1);
        filters.Add(apply, 2);
        filters.Add(clear, 3);
        model.PropertyChanged += (_, _) => filters.IsEnabled = !model.Busy;
        double[] widths = [1, 2.8, 1.5, 1.25];
        var list = new CollectionView
        {
            AutomationId = "CustomersList",
            ItemsLayout = new LinearItemsLayout(ItemsLayoutOrientation.Vertical),
            ItemTemplate = new DataTemplate(() => SampleViews.TableRow(widths, null,
                new Binding(nameof(CustomerRow.Id)), new Binding(nameof(CustomerRow.Company)),
                new Binding(nameof(CustomerRow.City)), new Binding(nameof(CustomerRow.Country)))),
        };
        var content = new Grid
        {
            RowSpacing = 8,
            RowDefinitions = { new(GridLength.Auto), new(GridLength.Star) },
        };
        content.Add(filters);
        content.Add(SampleViews.PagedList(model, list, ["Id", "Company", "City", "Country"], widths), 0, 1);
        Content = SampleViews.Pane("👥 Customers", "Filter, sort, and page through customers on the server.", model, content);
    }
}
