using System.Text.Json;
using ECommerce.Application.Abstractions;
using ECommerce.Domain.Ordering;

namespace ECommerce.Infrastructure.Payments;

/// <summary>
/// Stand-in for Stripe in development and tests. Only registered when Stripe is not configured
/// and the environment is not Production (see DependencyInjection).
/// Webhook body: {"orderId":"...","paymentReference":"..."} with header Stripe-Signature: fake.
/// </summary>
internal sealed class FakePaymentGateway : IPaymentGateway
{
    public const string Signature = "fake";

    public Task<PaymentSession> CreateSessionAsync(Order order, CancellationToken cancellationToken) =>
        Task.FromResult(new PaymentSession($"fake_{order.Id.Value:N}", new Uri($"https://payments.example.test/checkout/{order.Id.Value}")));

    public PaymentConfirmation? ParseWebhook(string payload, string? signature)
    {
        if (signature != Signature)
            throw new InvalidWebhookSignatureException("Fake webhook signature did not verify.");

        var body = JsonSerializer.Deserialize<FakeWebhook>(payload, JsonSerializerOptions.Web);
        return body is null ? null : new PaymentConfirmation(new OrderId(body.OrderId), body.PaymentReference);
    }

    private sealed record FakeWebhook(Guid OrderId, string PaymentReference);
}
