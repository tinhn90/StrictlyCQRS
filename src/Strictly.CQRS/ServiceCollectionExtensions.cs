using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Strictly.CQRS.Internal;

namespace Strictly.CQRS;

/// <summary>Registers Strictly.CQRS in an <see cref="IServiceCollection"/>.</summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IMediator"/>, <see cref="ISender"/> and <see cref="IPublisher"/>, the handlers found in the
    /// configured assemblies, and the configured pipeline behaviors.
    /// </summary>
    /// <example>
    /// <code>
    /// services.AddStrictlyCqrs(o =>
    /// {
    ///     o.RegisterServicesFromAssemblyContaining&lt;CreateOrderCommand&gt;();
    ///     o.AddLoggingBehavior();
    /// });
    /// </code>
    /// </example>
    public static IServiceCollection AddStrictlyCqrs(this IServiceCollection services, Action<StrictlyCqrsOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        var options = new StrictlyCqrsOptions();
        configure(options);

        var registry = GetOrAddRegistry(services);

        services.TryAddTransient<IMediator, Mediator>();
        services.TryAddTransient<ISender>(static sp => sp.GetRequiredService<IMediator>());
        services.TryAddTransient<IPublisher>(static sp => sp.GetRequiredService<IMediator>());

        if (options.LoggingOptions is not null)
        {
            services.RemoveAll<Behaviors.LoggingBehaviorOptions>();
            services.AddSingleton(options.LoggingOptions);
        }

        foreach (var (type, lifetime) in options.OpenBehaviors)
        {
            registry.AddOpenBehavior(type);
            services.TryAdd(new ServiceDescriptor(type, type, lifetime));
        }

        HandlerScanner.Register(services, registry, options);
        return services;
    }

    private static StrictlyCqrsRegistry GetOrAddRegistry(IServiceCollection services)
    {
        foreach (var descriptor in services)
        {
            if (descriptor.ServiceType == typeof(StrictlyCqrsRegistry) && descriptor.ImplementationInstance is StrictlyCqrsRegistry existing)
            {
                return existing;
            }
        }

        var registry = new StrictlyCqrsRegistry();
        services.AddSingleton(registry);
        return registry;
    }
}
