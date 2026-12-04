using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Shop.Application.Common;

namespace Shop.Application;

public static class DependencyInjection
{
    /// <summary>Services of the Application layer (validators, store). CQRS itself is registered by the host.</summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton<OrderStore>();
        services.AddValidatorsFromAssemblyContaining<OrderStore>(ServiceLifetime.Scoped, includeInternalTypes: true);
        return services;
    }
}
