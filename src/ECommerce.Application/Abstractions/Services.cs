using ECommerce.Domain.Ordering;
using ECommerce.Domain.Users;

namespace ECommerce.Application.Abstractions;

/// <summary>The caller of the current request.</summary>
public interface ICurrentUser
{
    /// <summary>Null for anonymous callers.</summary>
    UserId? Id { get; }
    bool IsAdmin { get; }
}

public static class CurrentUserExtensions
{
    // An extension member rather than a default interface member, so a fake or another
    // implementation can never return a different value from Id.
    extension(ICurrentUser user)
    {
        /// <summary>The signed-in user's id; throws if the endpoint forgot to require authentication.</summary>
        public UserId RequiredId => user.Id ?? throw new InvalidOperationException("This operation requires an authenticated user.");
    }
}

public interface IPasswordHasher
{
    string Hash(string password);
    /// <summary>
    /// Checks a password. Pass a null hash when there is no account: the check still costs the
    /// same time and fails, so response timing does not reveal which emails are registered.
    /// </summary>
    bool Verify(string password, string? hash);
}

public sealed record AccessToken(string Value, DateTimeOffset ExpiresAt);

public sealed record NewRefreshToken(string Value, string Hash);

public interface ITokenService
{
    TimeSpan RefreshTokenLifetime { get; }
    AccessToken CreateAccessToken(User user);
    NewRefreshToken CreateRefreshToken();
    string HashRefreshToken(string refreshToken);
}

public sealed record PaymentSession(string SessionId, Uri PaymentUrl);

/// <summary>A payment the provider confirmed, read from a verified webhook.</summary>
public sealed record PaymentConfirmation(OrderId OrderId, string PaymentReference);

public interface IPaymentGateway
{
    Task<PaymentSession> CreateSessionAsync(Order order, CancellationToken cancellationToken);

    /// <summary>
    /// Verifies the provider's signature and returns the confirmed payment, or null when the
    /// event is not a completed payment. Throws when the signature is invalid.
    /// </summary>
    PaymentConfirmation? ParseWebhook(string payload, string? signature);
}

public sealed record EmailMessage(string To, string Subject, string Body);

public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

/// <summary>Sends a message later (durably, so it survives restarts).</summary>
public interface IMessageScheduler
{
    Task ScheduleAsync(object message, TimeSpan delay, CancellationToken cancellationToken);
}

/// <summary>Raised when a webhook signature does not verify.</summary>
public sealed class InvalidWebhookSignatureException(string message, Exception? innerException = null)
    : Exception(message, innerException);
