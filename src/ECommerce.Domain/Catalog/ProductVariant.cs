using ECommerce.Domain.Common;

namespace ECommerce.Domain.Catalog;

/// <summary>One purchasable option of a product (a size and colour combination) with its own stock.</summary>
public sealed class ProductVariant : Entity<VariantId>
{
    public const int SkuMaxLength = 64;
    public const int OptionMaxLength = 30;

    public string Sku { get; private set; } = null!;
    public string Size { get; private set; } = null!;
    public string Color { get; private set; } = null!;
    public int StockOnHand { get; private set; }

    private ProductVariant() { }

    internal static ProductVariant Create(string sku, string size, string color, int stock) => new()
    {
        Id = VariantId.New(),
        Sku = sku,
        Size = size,
        Color = color,
        StockOnHand = stock,
    };

    internal void Increase(int quantity) => StockOnHand += quantity;

    internal void Decrease(int quantity) => StockOnHand -= quantity;
}
