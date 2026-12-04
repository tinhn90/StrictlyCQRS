using Microsoft.Extensions.Logging;
using Strictly.CQRS;

namespace Shop.Application;

/// <summary>
/// Runs for commands only: the IBaseCommand constraint makes Strictly.CQRS skip it for queries.
/// In a real app this is where a database transaction would go.
/// </summary>
public sealed class AuditBehavior<TRequest, TResponse>(ILogger<AuditBehavior<TRequest, TResponse>> logger) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IBaseCommand
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        logger.LogInformation("AUDIT command {Command}: {@Request}", typeof(TRequest).Name, request);
        return await next();
    }
}
