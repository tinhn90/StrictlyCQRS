using FluentValidation;
using FluentValidation.Results;

namespace Strictly.CQRS.FluentValidation;

/// <summary>
/// Runs every <see cref="IValidator{T}"/> registered for the request before the handler, and throws
/// <see cref="ValidationException"/> with all failures if any validator fails. Requests without validators pass through.
/// </summary>
public sealed class ValidationBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IBaseRequest
{
    private readonly IValidator<TRequest>[] _validators;

    /// <summary>Creates the behavior.</summary>
    public ValidationBehavior(IEnumerable<IValidator<TRequest>> validators)
    {
        _validators = validators.ToArray();
    }

    /// <inheritdoc />
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(next);
        if (_validators.Length == 0) return await next().ConfigureAwait(false);

        var context = new ValidationContext<TRequest>(request);
        var failures = new List<ValidationFailure>();
        foreach (var validator in _validators)
        {
            var result = await validator.ValidateAsync(context, cancellationToken).ConfigureAwait(false);
            failures.AddRange(result.Errors);
        }

        if (failures.Count > 0) throw new ValidationException(failures);
        return await next().ConfigureAwait(false);
    }
}
