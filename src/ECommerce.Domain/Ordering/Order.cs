using ECommerce.Domain.Common;
using ECommerce.Domain.Users;

namespace ECommerce.Domain.Ordering;

/// <summary>
/// A placed order and its lifecycle:
/// PendingPayment → Paid → Shipped → Delivered, or → Cancelled before it ships.
/// </summary>
public sealed class Order : AggregateRoot<OrderId>
{
    /// <summary>An unpaid order is cancelled after this long and its stock goes back on sale.</summary>
    public static readonly TimeSpan PaymentWindow = TimeSpan.FromMinutes(30);

    public const int ReasonMaxLength = 500;

    private readonly List<OrderLine> _lines = [];

    public string OrderNumber { get; private set; } = null!;
    public UserId CustomerId { get; private set; }
    public ShippingAddress ShippingAddress { get; private set; } = null!;
    public Money Total { get; private set; } = null!;
    public OrderStatus Status { get; private set; }

    public DateTimeOffset PlacedAt { get; private set; }
    public DateTimeOffset? PaidAt { get; private set; }
    public string? PaymentReference { get; private set; }
    public DateTimeOffset? ShippedAt { get; private set; }
    public string? Carrier { get; private set; }
    public string? TrackingNumber { get; private set; }
    public DateTimeOffset? DeliveredAt { get; private set; }
    public DateTimeOffset? CancelledAt { get; private set; }
    public string? CancellationReason { get; private set; }

    /// <summary>Set once the stock of a cancelled order is back on sale, so it is never released twice.</summary>
    public bool StockReleased { get; private set; }

    public IReadOnlyList<OrderLine> Lines => _lines;

    private Order() { }

    public static Result<Order> Place(UserId customerId, ShippingAddress address, IReadOnlyCollection<OrderLineData> lines, DateTimeOffset now)
    {
        if (lines.Count == 0)
            return OrderErrors.NoLines;
        if (lines.Any(l => l.Quantity <= 0))
            return OrderErrors.QuantityMustBePositive;

        var currency = lines.First().UnitPrice.Currency;
        if (lines.Any(l => l.UnitPrice.Currency != currency))
            return OrderErrors.MixedCurrencies;

        var id = OrderId.New();
        var order = new Order
        {
            Id = id,
            OrderNumber = NumberFor(id, now),
            CustomerId = customerId,
            ShippingAddress = address,
            Status = OrderStatus.PendingPayment,
            PlacedAt = now,
        };
        order._lines.AddRange(lines.Select(OrderLine.From));
        order.Total = order._lines.Aggregate(Money.Zero(currency), (sum, line) => sum.Add(line.LineTotal));

        order.Raise(new OrderPlaced(order.Id, order.OrderNumber, customerId, order.Total.Amount, order.Total.Currency, now));
        return order;
    }

    /// <summary>
    /// Records a successful payment. Safe to call twice with the same reference, because
    /// payment providers retry webhooks.
    /// </summary>
    public Result MarkPaid(string paymentReference, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(paymentReference))
            return OrderErrors.PaymentReferenceRequired;

        if (Status is OrderStatus.Paid or OrderStatus.Shipped or OrderStatus.Delivered)
            return PaymentReference == paymentReference ? Result.Success() : OrderErrors.AlreadyPaid;
        if (Status is not OrderStatus.PendingPayment)
            return OrderErrors.InvalidTransition(Status, OrderStatus.Paid);

        Status = OrderStatus.Paid;
        PaidAt = now;
        PaymentReference = paymentReference;
        Raise(new OrderPaid(Id, OrderNumber, CustomerId, now));
        return Result.Success();
    }

    public Result Ship(string carrier, string trackingNumber, DateTimeOffset now)
    {
        if (Status is not OrderStatus.Paid)
            return OrderErrors.InvalidTransition(Status, OrderStatus.Shipped);
        if (string.IsNullOrWhiteSpace(carrier) || carrier.Length > 100 || string.IsNullOrWhiteSpace(trackingNumber) || trackingNumber.Length > 100)
            return OrderErrors.ShippingDetailsInvalid;

        Status = OrderStatus.Shipped;
        ShippedAt = now;
        Carrier = carrier.Trim();
        TrackingNumber = trackingNumber.Trim();
        Raise(new OrderShipped(Id, OrderNumber, CustomerId, Carrier, TrackingNumber));
        return Result.Success();
    }

    public Result MarkDelivered(DateTimeOffset now)
    {
        if (Status is not OrderStatus.Shipped)
            return OrderErrors.InvalidTransition(Status, OrderStatus.Delivered);

        Status = OrderStatus.Delivered;
        DeliveredAt = now;
        Raise(new OrderDelivered(Id, OrderNumber, CustomerId));
        return Result.Success();
    }

    /// <summary>Cancels an order that has not shipped. A paid order is cancelled too, and flagged for refund.</summary>
    public Result Cancel(string reason, DateTimeOffset now)
    {
        if (Status is OrderStatus.Cancelled)
            return Result.Success();
        if (Status is OrderStatus.Shipped or OrderStatus.Delivered)
            return OrderErrors.AlreadyShipped;

        reason = reason?.Trim() ?? string.Empty;
        if (reason.Length is 0 or > ReasonMaxLength)
            return OrderErrors.ReasonInvalid;

        var wasPaid = Status is OrderStatus.Paid;
        Status = OrderStatus.Cancelled;
        CancelledAt = now;
        CancellationReason = reason;
        Raise(new OrderCancelled(
            Id, OrderNumber, CustomerId, reason, wasPaid,
            [.. _lines.Select(l => new ReleasedStock(l.ProductId, l.VariantId, l.Quantity))]));
        return Result.Success();
    }

    /// <summary>Cancels the order if it is still unpaid after <see cref="PaymentWindow"/>. Otherwise does nothing.</summary>
    public bool ExpireIfUnpaid(DateTimeOffset now)
    {
        if (Status is not OrderStatus.PendingPayment || now < PlacedAt + PaymentWindow)
            return false;

        return Cancel("Payment was not received in time.", now).IsSuccess;
    }

    /// <summary>Records that a cancelled order's stock was put back. Returns false if it already was.</summary>
    public bool TryMarkStockReleased()
    {
        if (Status is not OrderStatus.Cancelled || StockReleased)
            return false;

        StockReleased = true;
        return true;
    }

    // Short, human-readable reference for emails and support: ORD-20261126-1A2B3C4D.
    // Uniqueness is enforced by a database index; the random half of a v7 GUID makes clashes unlikely.
    private static string NumberFor(OrderId id, DateTimeOffset now) =>
        $"ORD-{now:yyyyMMdd}-{id.Value.ToString("N")[^8..].ToUpperInvariant()}";
}

public static class OrderErrors
{
    public static readonly Error NotFound = Error.NotFound("Order.NotFound", "The order does not exist.");
    public static readonly Error NoLines = Error.Conflict("Order.NoLines", "An order needs at least one item.");
    public static readonly Error QuantityMustBePositive = Error.Validation("Order.QuantityMustBePositive", "Quantity must be greater than zero.");
    public static readonly Error MixedCurrencies = Error.Conflict("Order.MixedCurrencies", "All items in an order must use one currency.");
    public static readonly Error AddressInvalid = Error.Validation("Order.AddressInvalid", "The shipping address is incomplete.");
    public static readonly Error PaymentReferenceRequired = Error.Validation("Order.PaymentReferenceRequired", "A payment reference is required.");
    public static readonly Error AlreadyPaid = Error.Conflict("Order.AlreadyPaid", "The order was already paid with another payment.");
    public static readonly Error AlreadyShipped = Error.Conflict("Order.AlreadyShipped", "A shipped order cannot be cancelled.");
    public static readonly Error ShippingDetailsInvalid = Error.Validation("Order.ShippingDetailsInvalid", "Carrier and tracking number are required.");
    public static readonly Error ReasonInvalid = Error.Validation("Order.ReasonInvalid", $"A cancellation reason of at most {Order.ReasonMaxLength} characters is required.");

    public static Error InvalidTransition(OrderStatus from, OrderStatus to) =>
        Error.Conflict("Order.InvalidTransition", $"An order cannot go from {from} to {to}.");
}
