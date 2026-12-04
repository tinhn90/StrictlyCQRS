using Shop.Application.Common;
using Strictly.CQRS;

namespace Shop.Application.Orders;

public sealed record GetOrder(Guid Id) : IQuery<OrderDto?>;

public sealed class GetOrderHandler(OrderStore store) : IQueryHandler<GetOrder, OrderDto?>
{
    public Task<OrderDto?> Handle(GetOrder query, CancellationToken cancellationToken) =>
        Task.FromResult(store.Find(query.Id) is { } order ? OrderDto.From(order) : null);
}
