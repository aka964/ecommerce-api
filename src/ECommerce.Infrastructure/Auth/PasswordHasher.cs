using ECommerce.Application.Abstractions;
using AspNetPasswordHasher = Microsoft.AspNetCore.Identity.PasswordHasher<object>;
using PasswordVerificationResult = Microsoft.AspNetCore.Identity.PasswordVerificationResult;

namespace ECommerce.Infrastructure.Auth;

/// <summary>ASP.NET Core Identity's PBKDF2 hasher, without the rest of Identity.</summary>
internal sealed class PasswordHasher : IPasswordHasher
{
    private static readonly AspNetPasswordHasher Hasher = new();
    private static readonly object User = new();

    // A real hash of a random value: verifying against it costs the same as a real check.
    private static readonly string DummyHash = Hasher.HashPassword(User, Guid.NewGuid().ToString());

    public string Hash(string password) => Hasher.HashPassword(User, password);

    public bool Verify(string password, string? hash) =>
        Hasher.VerifyHashedPassword(User, hash ?? DummyHash, password) is not PasswordVerificationResult.Failed && hash is not null;
}
