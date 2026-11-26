using ECommerce.Application.Abstractions;
using ECommerce.Domain.Carts;
using ECommerce.Domain.Catalog;
using ECommerce.Domain.Common;
using ECommerce.Domain.Ordering;
using ECommerce.Domain.Users;
using Mediator;
using Microsoft.Extensions.Logging;

namespace ECommerce.Application.Features.Orders;

public sealed record CheckoutResult(Guid OrderId, string OrderNumber, decimal Total, string Currency, Uri? PaymentUrl);

public sealed record CheckoutCommand(Guid AddressId) : ICommand<Result<CheckoutResult>>;

/// <summary>
/// Turns the cart into an order in one transaction: reserve stock for every line, place the
/// order at today's prices, empty the cart. Nothing is saved unless every line can be reserved.
/// </summary>
public sealed partial class CheckoutHandler(
    IUserRepository users,
    ICartRepository carts,
    IProductRepository products,
    IOrderRepository orders,
    IPaymentGateway payments,
    ICurrentUser currentUser,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    ILogger<CheckoutHandler> logger) : ICommandHandler<CheckoutCommand, Result<CheckoutResult>>
{
    public static readonly Error StockChanged =
        Error.Conflict("Checkout.StockChanged", "Stock changed while you were checking out. Please try again.");

    public async ValueTask<Result<CheckoutResult>> Handle(CheckoutCommand command, CancellationToken cancellationToken)
    {
        var customerId = currentUser.RequiredId;
        var now = clock.GetUtcNow();

        var user = await users.GetByIdAsync(customerId, cancellationToken);
        if (user is null)
            return UserErrors.NotFound;

        // Resolved from the customer's own address book: someone else's address id is "not found".
        var address = user.ShippingAddressFor(new AddressId(command.AddressId));
        if (address.IsFailure)
            return address.Error;

        var cart = await carts.GetForCustomerAsync(customerId, cancellationToken);
        if (cart is null || cart.IsEmpty)
            return CartErrors.Empty;

        var lines = await ReserveStockAsync(cart, cancellationToken);
        if (lines.IsFailure)
            return lines.Error;

        var order = Order.Place(customerId, address.Value, lines.Value, now);
        if (order.IsFailure)
            return order.Error;

        orders.Add(order.Value);
        cart.Clear(now);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            return StockChanged;
        }

        return new CheckoutResult(
            order.Value.Id.Value, order.Value.OrderNumber, order.Value.Total.Amount, order.Value.Total.Currency,
            await TryCreatePaymentUrlAsync(order.Value, cancellationToken));
    }

    private async Task<Result<IReadOnlyCollection<OrderLineData>>> ReserveStockAsync(Domain.Carts.Cart cart, CancellationToken cancellationToken)
    {
        var productIds = cart.Items.Select(i => i.ProductId).Distinct().ToList();
        var catalog = (await products.GetByIdsAsync(productIds, cancellationToken)).ToDictionary(p => p.Id);

        var lines = new List<OrderLineData>(cart.Items.Count);
        foreach (var item in cart.Items)
        {
            if (!catalog.TryGetValue(item.ProductId, out var product))
                return CatalogErrors.ProductNotFound;

            var reserved = product.Reserve(item.VariantId, item.Quantity);
            if (reserved.IsFailure)
                return reserved.Error;

            var variant = product.FindVariant(item.VariantId)!;
            lines.Add(new OrderLineData(product.Id, variant.Id, product.Name, variant.Sku, variant.Size, variant.Color, product.UnitPrice, item.Quantity));
        }

        return lines;
    }

    // The order is already committed. If the payment provider is down, the customer can ask
    // for a new payment link; an unpaid order expires on its own after Order.PaymentWindow.
    private async Task<Uri?> TryCreatePaymentUrlAsync(Order order, CancellationToken cancellationToken)
    {
        try
        {
            return (await payments.CreateSessionAsync(order, cancellationToken)).PaymentUrl;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogPaymentSessionFailed(logger, ex, order.Id.Value);
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not create a payment session for order {OrderId}")]
    private static partial void LogPaymentSessionFailed(ILogger logger, Exception exception, Guid orderId);
}
