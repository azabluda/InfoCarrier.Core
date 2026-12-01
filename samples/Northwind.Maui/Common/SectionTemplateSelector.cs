// Licensed under the MIT license. See license.txt file in the project root for license information.

using Northwind.Maui.Customers;
using Northwind.Maui.Orders;
using Northwind.Maui.Transfer;

namespace Northwind.Maui;

internal sealed class SectionTemplateSelector : DataTemplateSelector
{
    public DataTemplate Customers { get; set; } = null!;
    public DataTemplate Orders { get; set; } = null!;
    public DataTemplate Transfer { get; set; } = null!;

    protected override DataTemplate OnSelectTemplate(object item, BindableObject container) => item switch
    {
        CustomersViewModel => Customers,
        OrdersViewModel => Orders,
        TransferViewModel => Transfer,
        _ => throw new ArgumentException("Unknown Northwind section.", nameof(item)),
    };
}
