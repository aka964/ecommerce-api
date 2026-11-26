using ECommerce.Application.Abstractions;
using ECommerce.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Infrastructure.Persistence.Readers;

internal sealed class AccountReader(AppDbContext db) : IAccountReader
{
    public async Task<ProfileDto?> GetProfileAsync(UserId id, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id, cancellationToken);
        return user is null
            ? null
            : new ProfileDto(
                user.Id.Value, user.Email.Value, user.FirstName, user.LastName, user.Role.ToString(),
                [.. user.Addresses.Select(a => new AddressDto(
                    a.Id.Value, a.Label, a.RecipientName, a.Phone, a.Street, a.City, a.State, a.Country, a.PostalCode))]);
    }
}
