using ECommerce.Application.Abstractions;
using ECommerce.Infrastructure.Auth;
using ECommerce.Infrastructure.Mailing;
using ECommerce.Infrastructure.Messaging;
using ECommerce.Infrastructure.Payments;
using ECommerce.Infrastructure.Persistence;
using ECommerce.Infrastructure.Persistence.Readers;
using ECommerce.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Wolverine.EntityFrameworkCore;

namespace ECommerce.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var database = configuration.GetConnectionString("Database")
            ?? throw new InvalidOperationException("ConnectionStrings:Database is not set.");

        // The DbContext also maps Wolverine's outbox tables, so events and data commit together.
        services.AddDbContextWithWolverineIntegration<AppDbContext>(options => options
            .UseNpgsql(database, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations", "shop"))
            .UseSnakeCaseNamingConvention());

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IBrandRepository, BrandRepository>();
        services.AddScoped<ICategoryRepository, CategoryRepository>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<ICartRepository, CartRepository>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<ICatalogReader, CatalogReader>();
        services.AddScoped<ICartReader, CartReader>();
        services.AddScoped<IOrderReader, OrderReader>();
        services.AddScoped<IAccountReader, AccountReader>();
        services.AddScoped<IMessageScheduler, WolverineMessageScheduler>();

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddOptions<JwtOptions>().Bind(configuration.GetSection(JwtOptions.SectionName)).ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton<ITokenService, JwtTokenService>();

        var stripe = configuration.GetSection(StripeOptions.SectionName).Get<StripeOptions>() ?? new StripeOptions();
        services.Configure<StripeOptions>(configuration.GetSection(StripeOptions.SectionName));
        if (stripe.IsConfigured)
            services.AddSingleton<IPaymentGateway, StripePaymentGateway>();
        else if (!environment.IsProduction())
            services.AddSingleton<IPaymentGateway, FakePaymentGateway>();
        else
            throw new InvalidOperationException("Stripe:SecretKey and Stripe:WebhookSecret are required in production.");

        var smtp = configuration.GetSection(SmtpOptions.SectionName).Get<SmtpOptions>() ?? new SmtpOptions();
        services.Configure<SmtpOptions>(configuration.GetSection(SmtpOptions.SectionName));
        if (smtp.IsConfigured)
            services.AddSingleton<IEmailSender, SmtpEmailSender>();
        else
            services.AddSingleton<IEmailSender, LoggingEmailSender>();

        return services;
    }
}
