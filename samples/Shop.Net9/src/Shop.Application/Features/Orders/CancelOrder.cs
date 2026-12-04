using Microsoft.Extensions.Caching.Hybrid;
using Shop.Application.Common;
using Strictly.CQRS;

namespace Shop.Application.Features.Orders;

/// <summary>A command that returns nothing.</summary>
public sealed record CancelOrder(Guid Id) : ICommand;

public sealed class CancelOrderHandler(OrderStore store, HybridCache cache) : ICommandHandler<CancelOrder>
{
    public async Task Handle(CancelOrder command, CancellationToken cancellationToken)
    {
        var order = store.Find(command.Id) ?? throw new NotFoundException($"Order {command.Id} not found.");
        order.Status = OrderStatus.Cancelled;

        await cache.RemoveAsync([CacheKeys.Order(command.Id), CacheKeys.OrderList], cancellationToken);
    }
}
