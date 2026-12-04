using FluentValidation;
using Shop.Application.Common;
using Strictly.CQRS;

namespace Shop.Application.Orders;

// Command + validator + handler in one file: F12 on CreateOrder shows the handler right here.

public sealed record CreateOrder(string Sku, int Quantity) : ICommand<Guid>;

public sealed class CreateOrderValidator : AbstractValidator<CreateOrder>
{
    public CreateOrderValidator()
    {
        RuleFor(x => x.Sku).NotEmpty().MaximumLength(20);
        RuleFor(x => x.Quantity).InclusiveBetween(1, 100);
    }
}

public sealed class CreateOrderHandler(OrderStore store, IPublisher publisher) : ICommandHandler<CreateOrder, Guid>
{
    public async Task<Guid> Handle(CreateOrder command, CancellationToken cancellationToken)
    {
        var order = new Order { Id = Guid.NewGuid(), Sku = command.Sku, Quantity = command.Quantity };
        store.Add(order);

        await publisher.Publish(new OrderPlaced(order.Id, order.Sku), cancellationToken);
        return order.Id;
    }
}
