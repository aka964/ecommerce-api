using ECommerce.Application.Abstractions;
using ECommerce.Domain.Users;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ECommerce.Api.Infrastructure;

/// <summary>Reads the caller from the validated JWT. Fails closed: a missing or malformed claim means anonymous.</summary>
internal sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public UserId? Id =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var id) ? new UserId(id) : null;

    public bool IsAdmin => Id is not null && accessor.HttpContext!.User.IsInRole(nameof(UserRole.Admin));
}
