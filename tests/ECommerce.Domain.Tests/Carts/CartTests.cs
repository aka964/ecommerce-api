using ECommerce.Domain.Carts;
using ECommerce.Domain.Catalog;
using ECommerce.Domain.Users;

namespace ECommerce.Domain.Tests.Carts;

public sealed class CartTests
{
    [Fact]
    public void Adding_the_same_variant_twice_merges_the_line()
    {
        var cart = Cart.CreateFor(UserId.New(), TestData.Now);
        var productId = ProductId.New();
        var variantId = VariantId.New();

        cart.AddItem(productId, variantId, 2, TestData.Now);
        cart.AddItem(productId, variantId, 3, TestData.Now);

        cart.Items.Should().ContainSingle().Which.Quantity.Should().Be(5);
    }

    [Fact]
    public void A_line_is_capped_at_the_maximum_quantity()
    {
        var cart = Cart.CreateFor(UserId.New(), TestData.Now);

        cart.AddItem(ProductId.New(), VariantId.New(), Cart.MaxQuantityPerLine + 1, TestData.Now)
            .Error.Should().Be(CartErrors.QuantityTooLarge);
    }

    [Fact]
    public void Removing_a_missing_item_is_not_found()
    {
        Cart.CreateFor(UserId.New(), TestData.Now).RemoveItem(VariantId.New(), TestData.Now)
            .Error.Should().Be(CartErrors.ItemNotFound);
    }
}
