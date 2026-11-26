using ECommerce.Domain.Catalog;
using ECommerce.Domain.Common;
using ECommerce.Domain.Ordering;
using ECommerce.Domain.Users;

namespace ECommerce.Domain.Tests;

internal static class TestData
{
    public static readonly DateTimeOffset Now = new(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);

    public static Money Usd(decimal amount) => Money.Create(amount).Value;

    public static Product PublishedProduct(int stock = 5, decimal price = 40m)
    {
        var product = Product.Create("Linen shirt", "Relaxed fit", BrandId.New(), CategoryId.New(), Usd(price)).Value;
        product.AddVariant("SHIRT-M-WHT", "M", "White", stock);
        product.Publish();
        return product;
    }

    public static ShippingAddress Address() =>
        ShippingAddress.Create("Sara Ali", "+9647700000000", "12 Main St", "Karbala", null, "Iraq", null).Value;

    public static OrderLineData Line(decimal unitPrice = 40m, int quantity = 2, string currency = "USD") => new(
        ProductId.New(), VariantId.New(), "Linen shirt", "SHIRT-M-WHT", "M", "White",
        Money.Create(unitPrice, currency).Value, quantity);

    public static Order PlacedOrder(params OrderLineData[] lines) =>
        Order.Place(UserId.New(), Address(), lines.Length == 0 ? [Line()] : lines, Now).Value;

    public static User Customer() =>
        User.Register(Email.Create("sara@example.test").Value, "Sara", "Ali", "hash", UserRole.Customer, Now).Value;
}
