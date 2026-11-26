using ECommerce.Api.Infrastructure;
using ECommerce.Application.Abstractions;
using ECommerce.Application.Features.Cart;
using ECommerce.Application.Features.Orders;
using ECommerce.Application.Features.Payments;
using ECommerce.Domain.Common;
using ECommerce.Domain.Ordering;
using Mediator;

namespace ECommerce.Api.Endpoints;

internal static partial class CartAndOrderEndpoints
{
    public sealed record QuantityRequest(int Quantity);
    public sealed record ReasonRequest(string Reason);
    public sealed record ShipRequest(string Carrier, string TrackingNumber);

    public static void MapCartAndOrderEndpoints(this IEndpointRouteBuilder app)
    {
        var cart = app.MapGroup("/api/cart").WithTags("Cart").RequireAuthorization();
        cart.MapGet("/", async (ISender sender, CancellationToken ct) => (await sender.Send(new GetMyCartQuery(), ct)).ToHttp());
        cart.MapPost("/items", async (AddCartItemCommand command, ISender sender, CancellationToken ct) => (await sender.Send(command, ct)).ToHttp());
        cart.MapPut("/items/{variantId:guid}", async (Guid variantId, QuantityRequest body, ISender sender, CancellationToken ct) =>
            (await sender.Send(new ChangeCartItemQuantityCommand(variantId, body.Quantity), ct)).ToHttp());
        cart.MapDelete("/items/{variantId:guid}", async (Guid variantId, ISender sender, CancellationToken ct) =>
            (await sender.Send(new RemoveCartItemCommand(variantId), ct)).ToHttp());

        var orders = app.MapGroup("/api/orders").WithTags("Orders").RequireAuthorization();
        orders.MapPost("/checkout", async (CheckoutCommand command, ISender sender, CancellationToken ct) =>
                (await sender.Send(command, ct)).ToCreated(result => $"/api/orders/{result.OrderId}"))
            .WithSummary("Place an order from the cart and get a payment link");
        orders.MapGet("/", async (int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetMyOrdersQuery(page ?? 1, pageSize ?? 20), ct)).ToHttp());
        orders.MapGet("/{orderId:guid}", async (Guid orderId, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetOrderQuery(orderId), ct)).ToHttp());
        orders.MapPost("/{orderId:guid}/payment-link", async (Guid orderId, ISender sender, CancellationToken ct) =>
            (await sender.Send(new RequestPaymentLinkCommand(orderId), ct)).ToHttp());
        orders.MapPost("/{orderId:guid}/cancel", async (Guid orderId, ReasonRequest body, ISender sender, CancellationToken ct) =>
            (await sender.Send(new CancelMyOrderCommand(orderId, body.Reason), ct)).ToHttp());

        var admin = app.MapGroup("/api/admin/orders").WithTags("Orders admin").RequireAuthorization(Policies.Admin);
        admin.MapGet("/", async (OrderStatus? status, int? page, int? pageSize, ISender sender, CancellationToken ct) =>
            (await sender.Send(new SearchOrdersQuery(status, page ?? 1, pageSize ?? 20), ct)).ToHttp());
        admin.MapPost("/{orderId:guid}/ship", async (Guid orderId, ShipRequest body, ISender sender, CancellationToken ct) =>
            (await sender.Send(new ShipOrderCommand(orderId, body.Carrier, body.TrackingNumber), ct)).ToHttp());
        admin.MapPost("/{orderId:guid}/deliver", async (Guid orderId, ISender sender, CancellationToken ct) =>
            (await sender.Send(new MarkOrderDeliveredCommand(orderId), ct)).ToHttp());
        admin.MapPost("/{orderId:guid}/cancel", async (Guid orderId, ReasonRequest body, ISender sender, CancellationToken ct) =>
            (await sender.Send(new CancelOrderCommand(orderId, body.Reason), ct)).ToHttp());

        app.MapPost("/api/payments/webhook", HandleWebhookAsync)
            .WithTags("Payments")
            .AllowAnonymous()
            .WithSummary("Payment provider callback; authenticated by its signature");
    }

    private static async Task<IResult> HandleWebhookAsync(
        HttpRequest request, IPaymentGateway payments, ISender sender, ILoggerFactory loggers, CancellationToken ct)
    {
        using var reader = new StreamReader(request.Body);
        var payload = await reader.ReadToEndAsync(ct);

        PaymentConfirmation? confirmation;
        try
        {
            confirmation = payments.ParseWebhook(payload, request.Headers["Stripe-Signature"].ToString());
        }
        catch (InvalidWebhookSignatureException)
        {
            return Results.BadRequest();
        }

        if (confirmation is null)
            return Results.Ok(); // An event we don't act on. Acknowledge so the provider stops retrying.

        var result = await sender.Send(new ConfirmPaymentCommand(confirmation.OrderId.Value, confirmation.PaymentReference), ct);

        // A payment for an order that expired meanwhile cannot be applied. It still has to be
        // acknowledged (retries would never succeed); the log is the signal to refund it.
        if (result.IsFailure && result.Error.Type is ErrorType.Conflict)
        {
            LogPaymentNotApplied(loggers.CreateLogger("Payments"), confirmation.OrderId.Value, result.Error.Code);
            return Results.Ok();
        }

        return result.IsSuccess ? Results.Ok() : ResultExtensions.Problem(result.Error);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Payment for order {OrderId} was not applied ({ErrorCode}); refund it")]
    private static partial void LogPaymentNotApplied(ILogger logger, Guid orderId, string errorCode);
}
