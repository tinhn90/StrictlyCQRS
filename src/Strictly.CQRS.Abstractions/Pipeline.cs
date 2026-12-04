namespace Strictly.CQRS;

/// <summary>Invokes the next step of the pipeline (the next behavior, or the handler).</summary>
/// <typeparam name="TResponse">The response type.</typeparam>
public delegate Task<TResponse> RequestHandlerDelegate<TResponse>();

/// <summary>
/// Wraps the handling of a request. Behaviors run in the order they were registered, the first one outermost.
/// To apply a behavior only to commands or only to queries, constrain <typeparamref name="TRequest"/>
/// to <see cref="IBaseCommand"/> or <see cref="IBaseQuery"/>: Strictly.CQRS skips behaviors whose constraints a request does not meet.
/// </summary>
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TResponse">The response type.</typeparam>
public interface IPipelineBehavior<in TRequest, TResponse>
    where TRequest : notnull
{
    /// <summary>Handles the request, calling <paramref name="next"/> to continue the pipeline.</summary>
    Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken);
}
