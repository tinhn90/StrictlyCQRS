using Microsoft.Extensions.Caching.Hybrid;
using Strictly.CQRS;

namespace Shop.Application.Behaviors;

/// <summary>
/// Caches query results with .NET 9 <see cref="HybridCache"/>. The constraints mean it only runs for queries that
/// implement <see cref="ICacheableQuery"/>: Strictly.CQRS skips it for every other request.
/// </summary>
public sealed class CachingBehavior<TRequest, TResponse>(HybridCache cache) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IBaseQuery, ICacheableQuery
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(next);
        return await cache.GetOrCreateAsync(request.CacheKey, async _ => await next(), cancellationToken: cancellationToken);
    }
}
