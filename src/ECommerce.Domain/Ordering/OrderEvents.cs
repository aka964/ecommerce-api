using ECommerce.Domain.Catalog;
using ECommerce.Domain.Common;
using ECommerce.Domain.Users;

namespace ECommerce.Domain.Ordering;

public sealed record OrderPlaced(OrderId OrderId, string OrderNumber, UserId CustomerId, decimal Total, string Currency, DateTimeOffset PlacedAt) : IDomainEvent;

public sealed record OrderPaid(OrderId OrderId, string OrderNumber, UserId CustomerId, DateTimeOffset PaidAt) : IDomainEvent;

public sealed record OrderShipped(OrderId OrderId, string OrderNumber, UserId CustomerId, string Carrier, string TrackingNumber) : IDomainEvent;

public sealed record OrderDelivered(OrderId OrderId, string OrderNumber, UserId CustomerId) : IDomainEvent;

/// <summary>Raised when an order is cancelled. Carries the lines so stock can be released.</summary>
public sealed record OrderCancelled(
    OrderId OrderId,
    string OrderNumber,
    UserId CustomerId,
    string Reason,
    bool WasPaid,
    IReadOnlyList<ReleasedStock> Lines) : IDomainEvent;

public sealed record ReleasedStock(ProductId ProductId, VariantId VariantId, int Quantity);
