using ECommerce.Api.Infrastructure;
using ECommerce.Application.Features.Auth;
using Mediator;

namespace ECommerce.Api.Endpoints;

internal static class AuthEndpoints
{
    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth").RequireRateLimiting(RateLimits.Auth);

        group.MapPost("/register", async (RegisterCommand command, ISender sender, CancellationToken ct) =>
                (await sender.Send(command, ct)).ToCreated(_ => "/api/account/me"))
            .WithSummary("Create a customer account");

        group.MapPost("/login", async (LoginCommand command, ISender sender, CancellationToken ct) =>
                (await sender.Send(command, ct)).ToHttp())
            .WithSummary("Sign in and get an access token and a refresh token");

        group.MapPost("/refresh", async (RefreshTokenCommand command, ISender sender, CancellationToken ct) =>
                (await sender.Send(command, ct)).ToHttp())
            .WithSummary("Exchange a refresh token for new tokens (the old one stops working)");

        group.MapPost("/logout", async (LogoutCommand command, ISender sender, CancellationToken ct) =>
                (await sender.Send(command, ct)).ToHttp())
            .RequireAuthorization()
            .WithSummary("Revoke a refresh token");
    }
}
