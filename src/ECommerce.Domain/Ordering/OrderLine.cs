using ECommerce.Domain.Catalog;
using ECommerce.Domain.Common;

namespace ECommerce.Domain.Ordering;

/// <summary>What the customer bought, frozen at the price and description of the moment of purchase.</summary>
public sealed class OrderLine
{
    public ProductId ProductId { get; private set; }
    public VariantId VariantId { get; private set; }
    public string ProductName { get; private set; } = null!;
    public string Sku { get; private set; } = null!;
    public string Size { get; private set; } = null!;
    public string Color { get; private set; } = null!;
    public Money UnitPrice { get; private set; } = null!;
    public int Quantity { get; private set; }

    public Money LineTotal => UnitPrice.Multiply(Quantity);

    private OrderLine() { }

    internal static OrderLine From(OrderLineData data) => new()
    {
        ProductId = data.ProductId,
        VariantId = data.VariantId,
        ProductName = data.ProductName,
        Sku = data.Sku,
        Size = data.Size,
        Color = data.Color,
        UnitPrice = data.UnitPrice,
        Quantity = data.Quantity,
    };
}

/// <summary>Input for <see cref="Order.Place"/>: a priced line taken from the catalog at checkout.</summary>
public sealed record OrderLineData(
    ProductId ProductId,
    VariantId VariantId,
    string ProductName,
    string Sku,
    string Size,
    string Color,
    Money UnitPrice,
    int Quantity);
