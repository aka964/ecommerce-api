using ECommerce.Application.Abstractions;
using ECommerce.Domain.Catalog;
using ECommerce.Domain.Common;
using ECommerce.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Infrastructure.Persistence.Readers;

internal sealed class CartReader(AppDbContext db) : ICartReader
{
    public async Task<CartDto> GetCartAsync(UserId customerId, CancellationToken cancellationToken)
    {
        var cart = await db.Carts.AsNoTracking().FirstOrDefaultAsync(c => c.CustomerId == customerId, cancellationToken);
        if (cart is null || cart.IsEmpty)
            return new CartDto([], 0m, Money.DefaultCurrency);

        var productIds = cart.Items.Select(i => i.ProductId).Distinct().ToList();
        var products = await db.Products.AsNoTracking()
            .Include(p => p.Variants)
            .Where(p => productIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, cancellationToken);

        var lines = new List<CartLineDto>(cart.Items.Count);
        foreach (var item in cart.Items)
        {
            if (!products.TryGetValue(item.ProductId, out var product) || product.FindVariant(item.VariantId) is not { } variant)
                continue;

            // Shown at today's price; the price is fixed only when the order is placed.
            var unitPrice = product.UnitPrice.Amount;
            var available = product.Status is ProductStatus.Published && variant.StockOnHand >= item.Quantity;
            lines.Add(new CartLineDto(
                product.Id.Value, variant.Id.Value, product.Name, variant.Sku, variant.Size, variant.Color,
                item.Quantity, unitPrice, unitPrice * item.Quantity, available));
        }

        var currency = products.Values.FirstOrDefault()?.Price.Currency ?? Money.DefaultCurrency;
        return new CartDto(lines, lines.Sum(l => l.LineTotal), currency);
    }
}
