using ECommerce.Application.Abstractions;
using ECommerce.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ECommerce.Infrastructure.Persistence;

public static partial class DatabaseSetup
{
    /// <summary>Applies pending migrations. Meant for development and tests; production runs migrations as a deploy step.</summary>
    public static async Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync(cancellationToken);
    }

    /// <summary>Creates the first administrator from Seed:AdminEmail / Seed:AdminPassword, if both are set and the account does not exist.</summary>
    public static async Task SeedAdminAsync(IServiceProvider services, IConfiguration configuration, CancellationToken cancellationToken = default)
    {
        var emailValue = configuration["Seed:AdminEmail"];
        var password = configuration["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(emailValue) || string.IsNullOrWhiteSpace(password))
            return;

        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var email = Email.Create(emailValue);
        if (email.IsFailure || await db.Users.AnyAsync(u => u.Email == email.Value, cancellationToken))
            return;

        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        var admin = User.Register(email.Value, "Shop", "Admin", hasher.Hash(password), UserRole.Admin, clock.GetUtcNow()).Value;
        admin.ClearDomainEvents();

        db.Users.Add(admin);
        await db.SaveChangesAsync(cancellationToken);

        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Seed");
        LogAdminCreated(logger);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Created the initial administrator account")]
    private static partial void LogAdminCreated(ILogger logger);
}
