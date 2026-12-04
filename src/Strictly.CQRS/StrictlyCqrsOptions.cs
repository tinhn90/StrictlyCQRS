using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Strictly.CQRS.Behaviors;

namespace Strictly.CQRS;

/// <summary>Configures <see cref="ServiceCollectionExtensions.AddStrictlyCqrs"/>.</summary>
public sealed class StrictlyCqrsOptions
{
    internal List<Assembly> Assemblies { get; } = new();

    internal List<(Type Type, ServiceLifetime Lifetime)> OpenBehaviors { get; } = new();

    internal LoggingBehaviorOptions? LoggingOptions { get; private set; }

    /// <summary>Lifetime of the handlers found by assembly scanning. Default: <see cref="ServiceLifetime.Scoped"/>.</summary>
    public ServiceLifetime HandlerLifetime { get; set; } = ServiceLifetime.Scoped;

    /// <summary>
    /// When <see langword="true"/> (the default), registration fails with a single exception listing every request
    /// in the scanned assemblies that has no handler, has more than one handler, or is both a command and a query.
    /// </summary>
    public bool ValidateHandlers { get; set; } = true;

    /// <summary>Optional filter: only types for which it returns <see langword="true"/> are scanned.</summary>
    public Func<Type, bool>? TypeFilter { get; set; }

    /// <summary>Scans <paramref name="assembly"/> for handlers and requests.</summary>
    public StrictlyCqrsOptions RegisterServicesFromAssembly(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        if (!Assemblies.Contains(assembly)) Assemblies.Add(assembly);
        return this;
    }

    /// <summary>Scans each of <paramref name="assemblies"/> for handlers and requests.</summary>
    public StrictlyCqrsOptions RegisterServicesFromAssemblies(params Assembly[] assemblies)
    {
        ArgumentNullException.ThrowIfNull(assemblies);
        foreach (var assembly in assemblies) RegisterServicesFromAssembly(assembly);
        return this;
    }

    /// <summary>Scans the assembly that contains <typeparamref name="T"/>.</summary>
    public StrictlyCqrsOptions RegisterServicesFromAssemblyContaining<T>() => RegisterServicesFromAssembly(typeof(T).Assembly);

    /// <summary>Scans the assembly that contains <paramref name="type"/>.</summary>
    public StrictlyCqrsOptions RegisterServicesFromAssemblyContaining(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return RegisterServicesFromAssembly(type.Assembly);
    }

    /// <summary>
    /// Adds an open generic pipeline behavior such as <c>typeof(MyBehavior&lt;,&gt;)</c>. Behaviors run in the order they are added,
    /// the first one outermost. A behavior whose generic constraints a request does not satisfy is skipped for that request,
    /// so <c>where TRequest : IBaseCommand</c> limits a behavior to commands.
    /// </summary>
    /// <param name="openBehaviorType">An open generic type with two type parameters (request, response) implementing <see cref="IPipelineBehavior{TRequest, TResponse}"/>.</param>
    /// <param name="lifetime">The behavior's lifetime. Default: <see cref="ServiceLifetime.Transient"/>.</param>
    public StrictlyCqrsOptions AddOpenBehavior(Type openBehaviorType, ServiceLifetime lifetime = ServiceLifetime.Transient)
    {
        ArgumentNullException.ThrowIfNull(openBehaviorType);
        if (!openBehaviorType.IsGenericTypeDefinition || openBehaviorType.GetGenericArguments().Length != 2)
        {
            throw new ArgumentException(
                $"{openBehaviorType} must be an open generic type with two type parameters (request, response), e.g. typeof(MyBehavior<,>).",
                nameof(openBehaviorType));
        }

        var implementsBehavior = openBehaviorType.GetInterfaces()
            .Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IPipelineBehavior<,>));
        if (!implementsBehavior)
        {
            throw new ArgumentException($"{openBehaviorType} does not implement IPipelineBehavior<TRequest, TResponse>.", nameof(openBehaviorType));
        }

        if (!OpenBehaviors.Any(b => b.Type == openBehaviorType)) OpenBehaviors.Add((openBehaviorType, lifetime));
        return this;
    }

    /// <summary>
    /// Adds <see cref="LoggingBehavior{TRequest, TResponse}"/>, which logs every request's duration and warns about slow ones.
    /// </summary>
    /// <param name="slowRequestThreshold">Requests slower than this are logged as warnings. Default: 500 ms.</param>
    public StrictlyCqrsOptions AddLoggingBehavior(TimeSpan? slowRequestThreshold = null)
    {
        LoggingOptions = new LoggingBehaviorOptions
        {
            SlowRequestThreshold = slowRequestThreshold ?? LoggingBehaviorOptions.DefaultSlowRequestThreshold,
        };
        return AddOpenBehavior(typeof(LoggingBehavior<,>));
    }
}
