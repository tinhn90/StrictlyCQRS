using Shop.Application.Behaviors;
using Shop.Application.Common;
using Strictly.CQRS;

namespace Shop.Application.Features.Orders;

/// <summary>A cached query: CachingBehavior applies because it implements <see cref="ICacheableQuery"/>.</summary>
public sealed record GetOrder(Guid Id) : IQuery<OrderDto?>, ICacheableQuery
{
    public string CacheKey => CacheKeys.Order(Id);
}

public sealed class GetOrderHandler(OrderStore store) : IQueryHandler<GetOrder, OrderDto?>
{
    public Task<OrderDto?> Handle(GetOrder query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return Task.FromResult(store.Find(query.Id) is { } order ? OrderDto.From(order) : null);
    }
}
