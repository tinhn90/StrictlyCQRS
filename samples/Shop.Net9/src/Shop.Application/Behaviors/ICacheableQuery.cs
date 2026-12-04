namespace Shop.Application.Behaviors;

/// <summary>Marks a query whose result <see cref="CachingBehavior{TRequest, TResponse}"/> caches under <see cref="CacheKey"/>.</summary>
public interface ICacheableQuery
{
    string CacheKey { get; }
}
