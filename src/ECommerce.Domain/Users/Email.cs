using System.Net.Mail;
using ECommerce.Domain.Common;

namespace ECommerce.Domain.Users;

/// <summary>A normalised (trimmed, lower-case) email address.</summary>
public sealed record Email
{
    public const int MaxLength = 254;

    public string Value { get; }

    private Email(string value) => Value = value;

    public static Result<Email> Create(string? value)
    {
        var normalized = value?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(normalized) || normalized.Length > MaxLength
            || !MailAddress.TryCreate(normalized, out var parsed) || parsed.Address != normalized)
            return UserErrors.EmailInvalid;

        return new Email(normalized);
    }

    public override string ToString() => Value;
}
