using System.ComponentModel.DataAnnotations;

namespace ECommerce.Infrastructure.Auth;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required] public string Issuer { get; init; } = null!;
    [Required] public string Audience { get; init; } = null!;

    /// <summary>HMAC signing key, at least 32 bytes. Comes from user-secrets or an environment variable, never appsettings.</summary>
    [Required, MinLength(32)] public string SigningKey { get; init; } = null!;

    [Range(1, 120)] public int AccessTokenMinutes { get; init; } = 15;
    [Range(1, 90)] public int RefreshTokenDays { get; init; } = 14;
}
