using Shop.Application.Common;
using Strictly.CQRS;

namespace Shop.Application.Orders;

/// <summary>A command that returns nothing.</summary>
public sealed record CancelOrder(Guid Id) : ICommand;

public sealed class CancelOrderHandler(OrderStore store) : ICommandHandler<CancelOrder>
{
    public Task Handle(CancelOrder command, CancellationToken cancellationToken)
    {
        var order = store.Find(command.Id) ?? throw new NotFoundException($"Order {command.Id} not found.");
        order.Status = OrderStatus.Cancelled;
        return Task.CompletedTask;
    }
}
