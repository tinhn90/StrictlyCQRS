using Shop.Application.Common;
using Shop.Application.Features.Orders;

namespace Shop.Tests;

/// <summary>A handler is a plain class: test it without the mediator.</summary>
public class HandlerTests
{
    [Fact]
    public async Task GetOrder_returns_null_for_unknown_id()
    {
        var handler = new GetOrderHandler(new OrderStore());

        Assert.Null(await handler.Handle(new GetOrder(Guid.NewGuid()), CancellationToken.None));
    }
}
