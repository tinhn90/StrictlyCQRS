using Microsoft.Extensions.DependencyInjection;

namespace Strictly.CQRS.FluentValidation;

/// <summary>Adds FluentValidation to Strictly.CQRS.</summary>
public static class StrictlyCqrsOptionsExtensions
{
    /// <summary>
    /// Adds <see cref="ValidationBehavior{TRequest, TResponse}"/> to the pipeline at the current position.
    /// Register your validators separately, for example with <c>services.AddValidatorsFromAssemblyContaining&lt;T&gt;()</c>
    /// from FluentValidation.DependencyInjectionExtensions.
    /// </summary>
    public static StrictlyCqrsOptions AddValidationBehavior(this StrictlyCqrsOptions options, ServiceLifetime lifetime = ServiceLifetime.Transient)
    {
        ArgumentNullException.ThrowIfNull(options);
        return options.AddOpenBehavior(typeof(ValidationBehavior<,>), lifetime);
    }
}
