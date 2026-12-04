using Shop.Application.Common;
using Strictly.CQRS;

namespace Shop.Application.Orders;

public sealed record ListOrders : IQuery<IReadOnlyList<OrderDto>>;

public sealed class ListOrdersHandler(OrderStore store) : IQueryHandler<ListOrders, IReadOnlyList<OrderDto>>
{
    public Task<IReadOnlyList<OrderDto>> Handle(ListOrders query, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<OrderDto>>(store.All().Select(OrderDto.From).ToList());
}
