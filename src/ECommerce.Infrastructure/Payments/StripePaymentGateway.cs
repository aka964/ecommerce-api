using ECommerce.Application.Abstractions;
using ECommerce.Domain.Ordering;
using Microsoft.Extensions.Options;
using Stripe;
using Stripe.Checkout;

namespace ECommerce.Infrastructure.Payments;

public sealed class StripeOptions
{
    public const string SectionName = "Stripe";

    public string? SecretKey { get; init; }
    public string? WebhookSecret { get; init; }

    /// <summary>Where Stripe sends the customer after paying or cancelling, e.g. the shop's order page.</summary>
    public Uri SuccessUrl { get; init; } = new("https://localhost/orders/success");
    public Uri CancelUrl { get; init; } = new("https://localhost/orders/cancelled");

    public bool IsConfigured => !string.IsNullOrWhiteSpace(SecretKey) && !string.IsNullOrWhiteSpace(WebhookSecret);
}

/// <summary>Stripe Checkout. The order id travels in the session metadata and comes back in the webhook.</summary>
internal sealed class StripePaymentGateway(IOptions<StripeOptions> options) : IPaymentGateway
{
    private const string OrderIdKey = "order_id";
    private readonly StripeOptions _options = options.Value;
    private readonly StripeClient _client = new(options.Value.SecretKey);

    public async Task<PaymentSession> CreateSessionAsync(Order order, CancellationToken cancellationToken)
    {
        var session = await new SessionService(_client).CreateAsync(new SessionCreateOptions
        {
            Mode = "payment",
            ClientReferenceId = order.Id.Value.ToString(),
            SuccessUrl = _options.SuccessUrl.ToString(),
            CancelUrl = _options.CancelUrl.ToString(),
            ExpiresAt = DateTime.UtcNow.AddMinutes(Math.Max(30, Order.PaymentWindow.TotalMinutes)),
            Metadata = new Dictionary<string, string> { [OrderIdKey] = order.Id.Value.ToString() },
            PaymentIntentData = new SessionPaymentIntentDataOptions
            {
                Metadata = new Dictionary<string, string> { [OrderIdKey] = order.Id.Value.ToString() },
            },
            LineItems = [.. order.Lines.Select(line => new SessionLineItemOptions
            {
                Quantity = line.Quantity,
                PriceData = new SessionLineItemPriceDataOptions
                {
                    Currency = line.UnitPrice.Currency.ToLowerInvariant(),
                    UnitAmount = line.UnitPrice.MinorUnits,
                    ProductData = new SessionLineItemPriceDataProductDataOptions { Name = $"{line.ProductName} ({line.Size}, {line.Color})" },
                },
            })],
        }, cancellationToken: cancellationToken);

        return new PaymentSession(session.Id, new Uri(session.Url));
    }

    public PaymentConfirmation? ParseWebhook(string payload, string? signature)
    {
        Event stripeEvent;
        try
        {
            stripeEvent = EventUtility.ConstructEvent(payload, signature, _options.WebhookSecret, throwOnApiVersionMismatch: false);
        }
        catch (StripeException ex)
        {
            throw new InvalidWebhookSignatureException("Stripe webhook signature did not verify.", ex);
        }

        if (stripeEvent.Type != EventTypes.CheckoutSessionCompleted
            || stripeEvent.Data.Object is not Session { PaymentStatus: "paid" } session
            || !session.Metadata.TryGetValue(OrderIdKey, out var orderId)
            || !Guid.TryParse(orderId, out var id))
            return null;

        return new PaymentConfirmation(new OrderId(id), session.PaymentIntentId ?? session.Id);
    }
}
