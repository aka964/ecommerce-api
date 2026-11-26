using ECommerce.Domain.Common;

namespace ECommerce.Domain.Catalog;

public static class CatalogErrors
{
    public static readonly Error BrandNotFound = Error.NotFound("Brand.NotFound", "The brand does not exist.");
    public static readonly Error BrandNameInvalid = Error.Validation("Brand.NameInvalid", $"Brand name is required and at most {Brand.NameMaxLength} characters.");
    public static readonly Error BrandNameTaken = Error.Conflict("Brand.NameTaken", "A brand with this name already exists.");
    public static readonly Error BrandInUse = Error.Conflict("Brand.InUse", "The brand still has products.");

    public static readonly Error CategoryNotFound = Error.NotFound("Category.NotFound", "The category does not exist.");
    public static readonly Error CategoryNameInvalid = Error.Validation("Category.NameInvalid", $"Category name is required and at most {Category.NameMaxLength} characters.");
    public static readonly Error CategoryNameTaken = Error.Conflict("Category.NameTaken", "A category with this name already exists.");
    public static readonly Error CategoryInUse = Error.Conflict("Category.InUse", "The category still has products.");

    public static readonly Error ProductNotFound = Error.NotFound("Product.NotFound", "The product does not exist.");
    public static readonly Error ProductNameInvalid = Error.Validation("Product.NameInvalid", $"Product name is required and at most {Product.NameMaxLength} characters.");
    public static readonly Error DescriptionTooLong = Error.Validation("Product.DescriptionTooLong", $"Description is at most {Product.DescriptionMaxLength} characters.");
    public static readonly Error PriceMustBePositive = Error.Validation("Product.PriceMustBePositive", "Price must be greater than zero.");
    public static readonly Error CurrencyMismatch = Error.Validation("Product.CurrencyMismatch", "A product keeps one currency.");
    public static readonly Error DiscountOutOfRange = Error.Validation("Product.DiscountOutOfRange", $"Discount must be between 0 and {Product.MaxDiscountPercent} percent.");
    public static readonly Error ProductArchived = Error.Conflict("Product.Archived", "An archived product cannot be changed.");
    public static readonly Error NoVariants = Error.Conflict("Product.NoVariants", "Add at least one variant before publishing.");
    public static readonly Error ImageUrlInvalid = Error.Validation("Product.ImageUrlInvalid", "Image URL must be an absolute http(s) URL.");
    public static readonly Error TooManyImages = Error.Conflict("Product.TooManyImages", $"A product has at most {Product.MaxImages} images.");

    public static readonly Error VariantNotFound = Error.NotFound("Variant.NotFound", "The product variant does not exist.");
    public static readonly Error SkuInvalid = Error.Validation("Variant.SkuInvalid", $"SKU is required and at most {ProductVariant.SkuMaxLength} characters.");
    public static readonly Error VariantOptionInvalid = Error.Validation("Variant.OptionInvalid", $"Size and colour are required and at most {ProductVariant.OptionMaxLength} characters.");
    public static readonly Error DuplicateSku = Error.Conflict("Variant.DuplicateSku", "Another variant already uses this SKU.");
    public static readonly Error DuplicateVariant = Error.Conflict("Variant.Duplicate", "This size and colour already exist.");
    public static readonly Error QuantityMustBePositive = Error.Validation("Stock.QuantityMustBePositive", "Quantity must be greater than zero.");

    public static Error NotForSale(string productName) =>
        Error.Conflict("Product.NotForSale", $"'{productName}' is not for sale.");

    public static Error InsufficientStock(string productName, string sku) =>
        Error.Conflict("Stock.Insufficient", $"Not enough stock for '{productName}' ({sku}).");
}
