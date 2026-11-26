using ECommerce.Domain.Catalog;

namespace ECommerce.Domain.Tests.Catalog;

public sealed class ProductTests
{
    [Fact]
    public void Create_rejects_a_blank_name()
    {
        var result = Product.Create("  ", null, BrandId.New(), CategoryId.New(), TestData.Usd(10));

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(CatalogErrors.ProductNameInvalid);
    }

    [Fact]
    public void Publish_requires_at_least_one_variant()
    {
        var product = Product.Create("Shirt", null, BrandId.New(), CategoryId.New(), TestData.Usd(10)).Value;

        product.Publish().Error.Should().Be(CatalogErrors.NoVariants);
        product.Status.Should().Be(ProductStatus.Draft);
    }

    [Fact]
    public void Reserve_takes_stock_out()
    {
        var product = TestData.PublishedProduct(stock: 5);
        var variant = product.Variants[0];

        product.Reserve(variant.Id, 3).IsSuccess.Should().BeTrue();

        variant.StockOnHand.Should().Be(2);
    }

    [Fact]
    public void Reserve_never_goes_below_zero()
    {
        var product = TestData.PublishedProduct(stock: 2);
        var variant = product.Variants[0];

        var result = product.Reserve(variant.Id, 3);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be("Stock.Insufficient");
        variant.StockOnHand.Should().Be(2);
    }

    [Fact]
    public void Reserve_fails_for_a_product_that_is_not_on_sale()
    {
        var product = TestData.PublishedProduct();
        product.Archive();

        product.Reserve(product.Variants[0].Id, 1).IsFailure.Should().BeTrue();
    }

    [Fact]
    public void Release_puts_stock_back_even_when_archived()
    {
        var product = TestData.PublishedProduct(stock: 5);
        var variant = product.Variants[0];
        product.Reserve(variant.Id, 2);
        product.Archive();

        product.Release(variant.Id, 2).IsSuccess.Should().BeTrue();

        variant.StockOnHand.Should().Be(5);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(91)]
    public void ApplyDiscount_rejects_out_of_range_percentages(int percent)
    {
        TestData.PublishedProduct().ApplyDiscount(percent).IsFailure.Should().BeTrue();
    }

    [Fact]
    public void UnitPrice_includes_the_discount()
    {
        var product = TestData.PublishedProduct(price: 40m);

        product.ApplyDiscount(25);

        product.UnitPrice.Amount.Should().Be(30m);
    }

    [Fact]
    public void AddVariant_rejects_a_duplicate_sku()
    {
        var product = TestData.PublishedProduct();

        product.AddVariant("shirt-m-wht", "L", "Black", 1).Error.Should().Be(CatalogErrors.DuplicateSku);
    }
}
