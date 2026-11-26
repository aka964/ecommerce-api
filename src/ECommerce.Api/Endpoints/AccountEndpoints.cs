using ECommerce.Api.Infrastructure;
using ECommerce.Application.Features.Account;
using Mediator;

namespace ECommerce.Api.Endpoints;

internal static class AccountEndpoints
{
    public static void MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/account").WithTags("Account").RequireAuthorization();

        group.MapGet("/me", async (ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetMyProfileQuery(), ct)).ToHttp());

        group.MapPut("/me", async (UpdateProfileCommand command, ISender sender, CancellationToken ct) =>
            (await sender.Send(command, ct)).ToHttp());

        group.MapPost("/me/password", async (ChangePasswordCommand command, ISender sender, CancellationToken ct) =>
            (await sender.Send(command, ct)).ToHttp());

        group.MapPost("/me/addresses", async (AddressInput address, ISender sender, CancellationToken ct) =>
            (await sender.Send(new AddAddressCommand(address), ct)).ToCreated(id => $"/api/account/me/addresses/{id}"));

        group.MapPut("/me/addresses/{addressId:guid}", async (Guid addressId, AddressInput address, ISender sender, CancellationToken ct) =>
            (await sender.Send(new UpdateAddressCommand(addressId, address), ct)).ToHttp());

        group.MapDelete("/me/addresses/{addressId:guid}", async (Guid addressId, ISender sender, CancellationToken ct) =>
            (await sender.Send(new RemoveAddressCommand(addressId), ct)).ToHttp());
    }
}
