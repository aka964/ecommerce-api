namespace ECommerce.Domain.Catalog;

public readonly record struct BrandId(Guid Value)
{
    public static BrandId New() => new(Guid.CreateVersion7());
}

public readonly record struct CategoryId(Guid Value)
{
    public static CategoryId New() => new(Guid.CreateVersion7());
}

public readonly record struct ProductId(Guid Value)
{
    public static ProductId New() => new(Guid.CreateVersion7());
}

public readonly record struct VariantId(Guid Value)
{
    public static VariantId New() => new(Guid.CreateVersion7());
}
