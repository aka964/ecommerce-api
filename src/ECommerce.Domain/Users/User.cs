using ECommerce.Domain.Common;
using ECommerce.Domain.Ordering;

namespace ECommerce.Domain.Users;

/// <summary>An account: credentials, sign-in protection, refresh tokens and the address book.</summary>
public sealed class User : AggregateRoot<UserId>
{
    public const int NameMaxLength = 100;
    public const int MaxFailedLogins = 5;
    public const int MaxAddresses = 10;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    private readonly List<RefreshToken> _refreshTokens = [];
    private readonly List<Address> _addresses = [];

    public Email Email { get; private set; } = null!;
    public string FirstName { get; private set; } = null!;
    public string LastName { get; private set; } = null!;
    public string PasswordHash { get; private set; } = null!;
    public UserRole Role { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public int FailedLoginCount { get; private set; }
    public DateTimeOffset? LockedUntil { get; private set; }

    public IReadOnlyList<RefreshToken> RefreshTokens => _refreshTokens;
    public IReadOnlyList<Address> Addresses => _addresses;

    public string FullName => $"{FirstName} {LastName}";

    private User() { }

    /// <param name="passwordHash">Already hashed by the application; the domain never sees a plain password.</param>
    public static Result<User> Register(Email email, string firstName, string lastName, string passwordHash, UserRole role, DateTimeOffset now)
    {
        var names = ValidateNames(firstName, lastName);
        if (names.IsFailure)
            return names.Error;

        var user = new User
        {
            Id = UserId.New(),
            Email = email,
            FirstName = names.Value.First,
            LastName = names.Value.Last,
            PasswordHash = passwordHash,
            Role = role,
            CreatedAt = now,
        };
        user.Raise(new UserRegistered(user.Id, email.Value, user.FirstName));
        return user;
    }

    public Result UpdateProfile(string firstName, string lastName)
    {
        var names = ValidateNames(firstName, lastName);
        if (names.IsFailure)
            return names.Error;

        (FirstName, LastName) = names.Value;
        return Result.Success();
    }

    public bool IsLockedOut(DateTimeOffset now) => LockedUntil is { } until && now < until;

    /// <summary>Counts a wrong password and locks the account after <see cref="MaxFailedLogins"/> in a row.</summary>
    public void RecordFailedLogin(DateTimeOffset now)
    {
        FailedLoginCount++;
        if (FailedLoginCount >= MaxFailedLogins)
        {
            LockedUntil = now + LockoutDuration;
            FailedLoginCount = 0;
        }
    }

    public void RecordSuccessfulLogin()
    {
        FailedLoginCount = 0;
        LockedUntil = null;
    }

    public void ChangePassword(string newPasswordHash, DateTimeOffset now)
    {
        PasswordHash = newPasswordHash;
        // Every device must sign in again with the new password.
        foreach (var token in _refreshTokens)
            token.Revoke(now);
    }

    /// <summary>Starts a new token family for a fresh sign-in.</summary>
    public void IssueRefreshToken(string tokenHash, DateTimeOffset now, TimeSpan lifetime)
    {
        PruneExpiredTokens(now);
        _refreshTokens.Add(RefreshToken.Create(tokenHash, Guid.CreateVersion7(), now, lifetime));
    }

    /// <summary>
    /// Swaps a refresh token for a new one in the same family. Presenting a token that was
    /// already used means it leaked: the whole family is revoked and the caller must sign in again.
    /// </summary>
    public Result RotateRefreshToken(string presentedHash, string newHash, DateTimeOffset now, TimeSpan lifetime)
    {
        var token = _refreshTokens.Find(t => t.TokenHash == presentedHash);
        if (token is null)
            return UserErrors.RefreshTokenInvalid;

        if (token.RevokedAt is not null)
        {
            foreach (var sibling in _refreshTokens.Where(t => t.FamilyId == token.FamilyId))
                sibling.Revoke(now);
            return UserErrors.RefreshTokenReused;
        }

        if (!token.IsActive(now))
            return UserErrors.RefreshTokenInvalid;

        token.Revoke(now);
        _refreshTokens.Add(RefreshToken.Create(newHash, token.FamilyId, now, lifetime));
        return Result.Success();
    }

    /// <summary>Signs out the device that holds this token.</summary>
    public void RevokeRefreshToken(string tokenHash, DateTimeOffset now)
    {
        var token = _refreshTokens.Find(t => t.TokenHash == tokenHash);
        if (token is null)
            return;

        foreach (var sibling in _refreshTokens.Where(t => t.FamilyId == token.FamilyId))
            sibling.Revoke(now);
    }

    public Result<AddressId> AddAddress(AddressDetails details)
    {
        if (_addresses.Count >= MaxAddresses)
            return UserErrors.TooManyAddresses;

        var validated = ValidateAddress(details);
        if (validated.IsFailure)
            return validated.Error;

        var address = Address.Create(validated.Value);
        _addresses.Add(address);
        return address.Id;
    }

    public Result UpdateAddress(AddressId addressId, AddressDetails details)
    {
        var address = _addresses.Find(a => a.Id == addressId);
        if (address is null)
            return UserErrors.AddressNotFound;

        var validated = ValidateAddress(details);
        if (validated.IsFailure)
            return validated.Error;

        address.Apply(validated.Value);
        return Result.Success();
    }

    public Result RemoveAddress(AddressId addressId) =>
        _addresses.RemoveAll(a => a.Id == addressId) > 0 ? Result.Success() : UserErrors.AddressNotFound;

    /// <summary>Copies one of the user's own addresses for an order. Another user's address is not found.</summary>
    public Result<ShippingAddress> ShippingAddressFor(AddressId addressId)
    {
        var address = _addresses.Find(a => a.Id == addressId);
        if (address is null)
            return UserErrors.AddressNotFound;

        return ShippingAddress.Create(address.RecipientName, address.Phone, address.Street, address.City, address.State, address.Country, address.PostalCode);
    }

    private void PruneExpiredTokens(DateTimeOffset now) =>
        _refreshTokens.RemoveAll(t => t.ExpiresAt < now - TimeSpan.FromDays(1));

    private static Result<(string First, string Last)> ValidateNames(string? firstName, string? lastName)
    {
        var first = firstName?.Trim();
        var last = lastName?.Trim();
        if (string.IsNullOrEmpty(first) || first.Length > NameMaxLength || string.IsNullOrEmpty(last) || last.Length > NameMaxLength)
            return UserErrors.NameInvalid;
        return (first, last);
    }

    private static Result<AddressDetails> ValidateAddress(AddressDetails d)
    {
        // Reuse the order's rules so every saved address is one an order can ship to.
        var asShipping = ShippingAddress.Create(d.RecipientName, d.Phone, d.Street, d.City, d.State, d.Country, d.PostalCode);
        if (asShipping.IsFailure)
            return UserErrors.AddressInvalid;

        var label = d.Label?.Trim();
        if (string.IsNullOrEmpty(label) || label.Length > 50)
            return UserErrors.AddressInvalid;

        var s = asShipping.Value;
        return new AddressDetails(label, s.RecipientName, s.Phone, s.Street, s.City, s.State, s.Country, s.PostalCode);
    }
}

public sealed record UserRegistered(UserId UserId, string Email, string FirstName) : IDomainEvent;

public static class UserErrors
{
    public static readonly Error NotFound = Error.NotFound("User.NotFound", "The user does not exist.");
    public static readonly Error EmailInvalid = Error.Validation("User.EmailInvalid", "The email address is not valid.");
    public static readonly Error EmailTaken = Error.Conflict("User.EmailTaken", "An account with this email already exists.");
    public static readonly Error NameInvalid = Error.Validation("User.NameInvalid", $"First and last name are required and at most {User.NameMaxLength} characters.");
    public static readonly Error InvalidCredentials = Error.Unauthorized("User.InvalidCredentials", "Email or password is incorrect.");
    public static readonly Error LockedOut = Error.Unauthorized("User.LockedOut", "Too many failed attempts. Try again later.");
    public static readonly Error RefreshTokenInvalid = Error.Unauthorized("User.RefreshTokenInvalid", "The refresh token is invalid or expired.");
    public static readonly Error RefreshTokenReused = Error.Unauthorized("User.RefreshTokenReused", "This refresh token was already used. Sign in again.");
    public static readonly Error AddressNotFound = Error.NotFound("Address.NotFound", "The address does not exist.");
    public static readonly Error AddressInvalid = Error.Validation("Address.Invalid", "The address is incomplete.");
    public static readonly Error TooManyAddresses = Error.Conflict("Address.TooMany", $"At most {User.MaxAddresses} saved addresses.");
}
