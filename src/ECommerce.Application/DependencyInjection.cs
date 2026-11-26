using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace ECommerce.Application;

public static class DependencyInjection
{
    /// <summary>Registers validators. Mediator itself is wired up in the host, where its source generator runs.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);
        return services;
    }
}

/// <summary>Marker for assembly scanning (Mediator, Wolverine handler discovery).</summary>
public sealed class ApplicationAssembly;
