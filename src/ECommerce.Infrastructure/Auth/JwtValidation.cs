using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace ECommerce.Infrastructure.Auth;

public static class JwtValidation
{
    /// <summary>The checks every incoming access token must pass. Mirrors what JwtTokenService issues.</summary>
    public static TokenValidationParameters Parameters(JwtOptions options) => new()
    {
        ValidateIssuer = true,
        ValidIssuer = options.Issuer,
        ValidateAudience = true,
        ValidAudience = options.Audience,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.SigningKey)),
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(30),
        NameClaimType = "sub",
        RoleClaimType = "role",
    };
}
