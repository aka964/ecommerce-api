using System.Globalization;
using ECommerce.Application.Abstractions;
using ECommerce.Domain.Ordering;
using ECommerce.Domain.Users;
using Microsoft.Extensions.Logging;

namespace ECommerce.Application.Messaging;

// Asynchronous reactions to domain events. Events reach these listeners through the
// transactional outbox and RabbitMQ, only after the change that raised them is committed.
// Each listener is safe to run twice: delivery is at-least-once.

/// <summary>Scheduled when an order is placed; cancels it if it is still unpaid when it arrives.</summary>
public sealed record ExpireUnpaidOrder(OrderId OrderId);

public sealed class OrderPlacedListener(IMessageScheduler scheduler, IUserRepository users, IEmailSender email)
{
    public async Task Handle(OrderPlaced placed, CancellationToken cancellationToken)
    {
        await scheduler.ScheduleAsync(new ExpireUnpaidOrder(placed.OrderId), Order.PaymentWindow, cancellationToken);

        var customer = await users.GetByIdAsync(placed.CustomerId, cancellationToken);
        if (customer is null)
            return;

        await email.SendAsync(new EmailMessage(
            customer.Email.Value,
            $"Order {placed.OrderNumber} received",
            $"Hi {customer.FirstName},\n\nWe received your order {placed.OrderNumber} for " +
            $"{placed.Total.ToString("0.00", CultureInfo.InvariantCulture)} {placed.Currency}. " +
            $"Please complete the payment within {Order.PaymentWindow.TotalMinutes:0} minutes to keep your items."),
            cancellationToken);
    }
}

public sealed partial class ExpireUnpaidOrderListener(
    IOrderRepository orders,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    ILogger<ExpireUnpaidOrderListener> logger)
{
    public async Task Handle(ExpireUnpaidOrder message, CancellationToken cancellationToken)
    {
        var order = await orders.GetByIdAsync(message.OrderId, cancellationToken);

        // Paid, shipped or already cancelled orders are left alone.
        if (order is null || !order.ExpireIfUnpaid(clock.GetUtcNow()))
            return;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        LogExpired(logger, order.Id.Value);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Order {OrderId} expired unpaid and was cancelled")]
    private static partial void LogExpired(ILogger logger, Guid orderId);
}

/// <summary>Puts the stock of a cancelled order back on sale, exactly once per order.</summary>
public sealed partial class OrderCancelledListener(
    IOrderRepository orders,
    IProductRepository products,
    IUserRepository users,
    IEmailSender email,
    IUnitOfWork unitOfWork,
    ILogger<OrderCancelledListener> logger)
{
    public async Task Handle(OrderCancelled cancelled, CancellationToken cancellationToken)
    {
        var order = await orders.GetByIdAsync(cancelled.OrderId, cancellationToken);
        if (order is null || !order.TryMarkStockReleased())
            return;

        var catalog = (await products.GetByIdsAsync([.. cancelled.Lines.Select(l => l.ProductId).Distinct()], cancellationToken))
            .ToDictionary(p => p.Id);

        foreach (var line in cancelled.Lines)
        {
            if (catalog.TryGetValue(line.ProductId, out var product))
                product.Release(line.VariantId, line.Quantity);
        }

        // The flag and the stock change commit together, so a redelivered event finds the flag set.
        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (cancelled.WasPaid)
            LogRefundNeeded(logger, cancelled.OrderId.Value);

        var customer = await users.GetByIdAsync(cancelled.CustomerId, cancellationToken);
        if (customer is not null)
        {
            await email.SendAsync(new EmailMessage(
                customer.Email.Value,
                $"Order {cancelled.OrderNumber} cancelled",
                $"Hi {customer.FirstName},\n\nYour order {cancelled.OrderNumber} was cancelled: {cancelled.Reason}" +
                (cancelled.WasPaid ? "\nYour payment will be refunded." : string.Empty)),
                cancellationToken);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Paid order {OrderId} was cancelled and needs a refund")]
    private static partial void LogRefundNeeded(ILogger logger, Guid orderId);
}

public sealed class OrderPaidListener(IUserRepository users, IEmailSender email)
{
    public async Task Handle(OrderPaid paid, CancellationToken cancellationToken) =>
        await NotifyAsync(users, email, paid.CustomerId, $"Payment received for {paid.OrderNumber}",
            $"Thank you! We received your payment for order {paid.OrderNumber} and are preparing it for shipping.",
            cancellationToken);

    internal static async Task NotifyAsync(IUserRepository users, IEmailSender email, UserId customerId, string subject, string text, CancellationToken cancellationToken)
    {
        var customer = await users.GetByIdAsync(customerId, cancellationToken);
        if (customer is not null)
            await email.SendAsync(new EmailMessage(customer.Email.Value, subject, $"Hi {customer.FirstName},\n\n{text}"), cancellationToken);
    }
}

public sealed class OrderShippedListener(IUserRepository users, IEmailSender email)
{
    public async Task Handle(OrderShipped shipped, CancellationToken cancellationToken) =>
        await OrderPaidListener.NotifyAsync(users, email, shipped.CustomerId, $"Order {shipped.OrderNumber} shipped",
            $"Your order {shipped.OrderNumber} is on its way with {shipped.Carrier}. Tracking number: {shipped.TrackingNumber}.",
            cancellationToken);
}

public sealed class OrderDeliveredListener(IUserRepository users, IEmailSender email)
{
    public async Task Handle(OrderDelivered delivered, CancellationToken cancellationToken) =>
        await OrderPaidListener.NotifyAsync(users, email, delivered.CustomerId, $"Order {delivered.OrderNumber} delivered",
            $"Your order {delivered.OrderNumber} was delivered. Enjoy!", cancellationToken);
}

public sealed class UserRegisteredListener(IEmailSender email)
{
    public async Task Handle(UserRegistered registered, CancellationToken cancellationToken) =>
        await email.SendAsync(new EmailMessage(
            registered.Email, "Welcome",
            $"Hi {registered.FirstName},\n\nYour account is ready. Happy shopping!"), cancellationToken);
}

/// <summary>The message listeners, registered explicitly with the message bus.</summary>
public static class Listeners
{
    public static readonly Type[] All =
    [
        typeof(OrderPlacedListener),
        typeof(ExpireUnpaidOrderListener),
        typeof(OrderCancelledListener),
        typeof(OrderPaidListener),
        typeof(OrderShippedListener),
        typeof(OrderDeliveredListener),
        typeof(UserRegisteredListener),
    ];
}
