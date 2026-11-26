using ECommerce.Application.Abstractions;
using ECommerce.Domain.Ordering;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Infrastructure.Persistence.Readers;

internal sealed class OrderReader(AppDbContext db) : IOrderReader
{
    public async Task<PagedResult<OrderSummaryDto>> SearchAsync(OrderSearch search, CancellationToken cancellationToken)
    {
        var query = db.Orders.AsNoTracking();
        if (search.CustomerId is { } customerId)
            query = query.Where(o => o.CustomerId == customerId);
        if (search.Status is { } status)
            query = query.Where(o => o.Status == status);

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(o => o.PlacedAt).ThenBy(o => o.Id)
            .Skip((search.Page - 1) * search.PageSize)
            .Take(search.PageSize)
            .Select(o => new OrderSummaryDto(
                o.Id.Value, o.OrderNumber, o.Status.ToString(), o.Total.Amount, o.Total.Currency, o.PlacedAt,
                o.Lines.Sum(l => l.Quantity)))
            .ToListAsync(cancellationToken);

        return new PagedResult<OrderSummaryDto>(items, search.Page, search.PageSize, total);
    }

    public async Task<OrderDetailsDto?> GetAsync(OrderId id, CancellationToken cancellationToken)
    {
        var order = await db.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.Id == id, cancellationToken);
        if (order is null)
            return null;

        var a = order.ShippingAddress;
        return new OrderDetailsDto(
            order.Id.Value, order.OrderNumber, order.CustomerId.Value, order.Status.ToString(),
            order.Total.Amount, order.Total.Currency, order.PlacedAt, order.PaidAt, order.ShippedAt,
            order.Carrier, order.TrackingNumber, order.DeliveredAt, order.CancelledAt, order.CancellationReason,
            new ShippingAddressDto(a.RecipientName, a.Phone, a.Street, a.City, a.State, a.Country, a.PostalCode),
            [.. order.Lines.Select(l => new OrderLineDto(
                l.ProductId.Value, l.VariantId.Value, l.ProductName, l.Sku, l.Size, l.Color,
                l.UnitPrice.Amount, l.Quantity, l.LineTotal.Amount))]);
    }
}
