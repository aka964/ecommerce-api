using ECommerce.Domain.Catalog;
using ECommerce.Domain.Common;
using ECommerce.Domain.Users;

namespace ECommerce.Domain.Carts;

public readonly record struct CartId(Guid Value)
{
    public static CartId New() => new(Guid.CreateVersion7());
}

/// <summary>
/// A customer's basket. It holds what and how many, not prices: prices are read at checkout,
/// so a cart never charges yesterday's price.
/// </summary>
public sealed class Cart : AggregateRoot<CartId>
{
    public const int MaxLines = 50;
    public const int MaxQuantityPerLine = 10;

    private readonly List<CartItem> _items = [];

    public UserId CustomerId { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public IReadOnlyList<CartItem> Items => _items;
    public bool IsEmpty => _items.Count == 0;

    private Cart() { }

    public static Cart CreateFor(UserId customerId, DateTimeOffset now) => new()
    {
        Id = CartId.New(),
        CustomerId = customerId,
        UpdatedAt = now,
    };

    /// <summary>Adds an item, or increases the quantity if the same variant is already in the cart.</summary>
    public Result AddItem(ProductId productId, VariantId variantId, int quantity, DateTimeOffset now)
    {
        if (quantity <= 0)
            return CartErrors.QuantityMustBePositive;

        var existing = _items.Find(i => i.VariantId == variantId);
        if (existing is not null)
            return SetQuantity(existing, existing.Quantity + quantity, now);

        if (_items.Count >= MaxLines)
            return CartErrors.TooManyLines;
        if (quantity > MaxQuantityPerLine)
            return CartErrors.QuantityTooLarge;

        _items.Add(CartItem.Create(productId, variantId, quantity));
        UpdatedAt = now;
        return Result.Success();
    }

    public Result ChangeQuantity(VariantId variantId, int quantity, DateTimeOffset now)
    {
        var item = _items.Find(i => i.VariantId == variantId);
        if (item is null)
            return CartErrors.ItemNotFound;
        if (quantity == 0)
        {
            _items.Remove(item);
            UpdatedAt = now;
            return Result.Success();
        }
        return quantity < 0 ? CartErrors.QuantityMustBePositive : SetQuantity(item, quantity, now);
    }

    public Result RemoveItem(VariantId variantId, DateTimeOffset now)
    {
        var removed = _items.RemoveAll(i => i.VariantId == variantId);
        if (removed == 0)
            return CartErrors.ItemNotFound;

        UpdatedAt = now;
        return Result.Success();
    }

    /// <summary>Empties the cart after a successful checkout.</summary>
    public void Clear(DateTimeOffset now)
    {
        _items.Clear();
        UpdatedAt = now;
    }

    private Result SetQuantity(CartItem item, int quantity, DateTimeOffset now)
    {
        if (quantity > MaxQuantityPerLine)
            return CartErrors.QuantityTooLarge;

        item.SetQuantity(quantity);
        UpdatedAt = now;
        return Result.Success();
    }
}

public sealed class CartItem
{
    public ProductId ProductId { get; private set; }
    public VariantId VariantId { get; private set; }
    public int Quantity { get; private set; }

    private CartItem() { }

    internal static CartItem Create(ProductId productId, VariantId variantId, int quantity) => new()
    {
        ProductId = productId,
        VariantId = variantId,
        Quantity = quantity,
    };

    internal void SetQuantity(int quantity) => Quantity = quantity;
}

public static class CartErrors
{
    public static readonly Error QuantityMustBePositive = Error.Validation("Cart.QuantityMustBePositive", "Quantity must be greater than zero.");
    public static readonly Error QuantityTooLarge = Error.Validation("Cart.QuantityTooLarge", $"At most {Cart.MaxQuantityPerLine} of one item per order.");
    public static readonly Error TooManyLines = Error.Conflict("Cart.TooManyLines", $"A cart holds at most {Cart.MaxLines} different items.");
    public static readonly Error ItemNotFound = Error.NotFound("Cart.ItemNotFound", "The item is not in the cart.");
    public static readonly Error Empty = Error.Conflict("Cart.Empty", "The cart is empty.");
}
