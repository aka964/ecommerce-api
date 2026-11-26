using ECommerce.Domain.Common;

namespace ECommerce.Domain.Catalog;

/// <summary>
/// A sellable item and its variants. Owns the stock of its variants, so stock can only
/// change through <see cref="Reserve"/>, <see cref="Release"/> and <see cref="Restock"/>.
/// </summary>
public sealed class Product : AggregateRoot<ProductId>
{
    public const int NameMaxLength = 200;
    public const int DescriptionMaxLength = 4000;
    public const int MaxDiscountPercent = 90;
    public const int MaxImages = 10;

    private readonly List<ProductVariant> _variants = [];
    private readonly List<string> _images = [];

    public string Name { get; private set; } = null!;
    public string Description { get; private set; } = string.Empty;
    public BrandId BrandId { get; private set; }
    public CategoryId CategoryId { get; private set; }
    public Money Price { get; private set; } = null!;
    public int DiscountPercent { get; private set; }
    public ProductStatus Status { get; private set; }

    /// <summary>Concurrency token. Two checkouts reserving the last item cannot both succeed.</summary>
    public uint Version { get; private set; }

    public IReadOnlyList<ProductVariant> Variants => _variants;
    public IReadOnlyList<string> Images => _images;

    /// <summary>What a customer pays for one unit right now.</summary>
    public Money UnitPrice => Price.ApplyDiscount(DiscountPercent);

    private Product() { }

    public static Result<Product> Create(string name, string? description, BrandId brandId, CategoryId categoryId, Money price)
    {
        var details = ValidateDetails(name, description);
        if (details.IsFailure)
            return details.Error;
        if (price.Amount <= 0)
            return CatalogErrors.PriceMustBePositive;

        return new Product
        {
            Id = ProductId.New(),
            Name = details.Value.Name,
            Description = details.Value.Description,
            BrandId = brandId,
            CategoryId = categoryId,
            Price = price,
            Status = ProductStatus.Draft,
        };
    }

    public Result UpdateDetails(string name, string? description, BrandId brandId, CategoryId categoryId)
    {
        if (Status is ProductStatus.Archived)
            return CatalogErrors.ProductArchived;

        var details = ValidateDetails(name, description);
        if (details.IsFailure)
            return details.Error;

        (Name, Description) = details.Value;
        BrandId = brandId;
        CategoryId = categoryId;
        return Result.Success();
    }

    public Result ChangePrice(Money price)
    {
        if (price.Amount <= 0)
            return CatalogErrors.PriceMustBePositive;
        if (price.Currency != Price.Currency)
            return CatalogErrors.CurrencyMismatch;

        Price = price;
        return Result.Success();
    }

    public Result ApplyDiscount(int percent)
    {
        if (percent is < 0 or > MaxDiscountPercent)
            return CatalogErrors.DiscountOutOfRange;

        DiscountPercent = percent;
        return Result.Success();
    }

    public Result<VariantId> AddVariant(string sku, string size, string color, int initialStock)
    {
        if (Status is ProductStatus.Archived)
            return CatalogErrors.ProductArchived;

        sku = sku?.Trim().ToUpperInvariant() ?? string.Empty;
        size = size?.Trim() ?? string.Empty;
        color = color?.Trim() ?? string.Empty;

        if (sku.Length is 0 or > ProductVariant.SkuMaxLength)
            return CatalogErrors.SkuInvalid;
        if (size.Length is 0 or > ProductVariant.OptionMaxLength || color.Length is 0 or > ProductVariant.OptionMaxLength)
            return CatalogErrors.VariantOptionInvalid;
        if (initialStock < 0)
            return CatalogErrors.QuantityMustBePositive;
        if (_variants.Any(v => v.Sku == sku))
            return CatalogErrors.DuplicateSku;
        if (_variants.Any(v => string.Equals(v.Size, size, StringComparison.OrdinalIgnoreCase)
                            && string.Equals(v.Color, color, StringComparison.OrdinalIgnoreCase)))
            return CatalogErrors.DuplicateVariant;

        var variant = ProductVariant.Create(sku, size, color, initialStock);
        _variants.Add(variant);
        return variant.Id;
    }

    public Result AddImage(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http"))
            return CatalogErrors.ImageUrlInvalid;
        if (_images.Count >= MaxImages)
            return CatalogErrors.TooManyImages;
        if (!_images.Contains(url))
            _images.Add(url);
        return Result.Success();
    }

    public void RemoveImage(string url) => _images.Remove(url);

    /// <summary>Makes the product purchasable. It needs at least one variant to sell.</summary>
    public Result Publish()
    {
        if (Status is ProductStatus.Archived)
            return CatalogErrors.ProductArchived;
        if (_variants.Count == 0)
            return CatalogErrors.NoVariants;

        Status = ProductStatus.Published;
        return Result.Success();
    }

    public void Archive() => Status = ProductStatus.Archived;

    public Result Restock(VariantId variantId, int quantity)
    {
        if (quantity <= 0)
            return CatalogErrors.QuantityMustBePositive;

        var variant = FindVariant(variantId);
        if (variant is null)
            return CatalogErrors.VariantNotFound;

        variant.Increase(quantity);
        return Result.Success();
    }

    /// <summary>Takes stock out for an order. Fails rather than going below zero.</summary>
    public Result Reserve(VariantId variantId, int quantity)
    {
        if (Status is not ProductStatus.Published)
            return CatalogErrors.NotForSale(Name);
        if (quantity <= 0)
            return CatalogErrors.QuantityMustBePositive;

        var variant = FindVariant(variantId);
        if (variant is null)
            return CatalogErrors.VariantNotFound;
        if (variant.StockOnHand < quantity)
            return CatalogErrors.InsufficientStock(Name, variant.Sku);

        variant.Decrease(quantity);
        return Result.Success();
    }

    /// <summary>Puts reserved stock back, e.g. when an order is cancelled. Works even if archived.</summary>
    public Result Release(VariantId variantId, int quantity)
    {
        if (quantity <= 0)
            return CatalogErrors.QuantityMustBePositive;

        var variant = FindVariant(variantId);
        if (variant is null)
            return CatalogErrors.VariantNotFound;

        variant.Increase(quantity);
        return Result.Success();
    }

    public ProductVariant? FindVariant(VariantId variantId) => _variants.Find(v => v.Id == variantId);

    private static Result<(string Name, string Description)> ValidateDetails(string? name, string? description)
    {
        var trimmedName = name?.Trim();
        if (string.IsNullOrEmpty(trimmedName) || trimmedName.Length > NameMaxLength)
            return CatalogErrors.ProductNameInvalid;

        var trimmedDescription = description?.Trim() ?? string.Empty;
        if (trimmedDescription.Length > DescriptionMaxLength)
            return CatalogErrors.DescriptionTooLong;

        return (trimmedName, trimmedDescription);
    }
}
