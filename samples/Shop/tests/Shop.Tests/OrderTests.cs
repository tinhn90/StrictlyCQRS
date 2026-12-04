using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Shop.Application.Common;
using Shop.Application.Orders;
using Strictly.CQRS;

namespace Shop.Tests;

public class HandlerTests
{
    // A handler is a plain class: test it without the mediator.
    [Fact]
    public async Task GetOrder_returns_null_for_unknown_id()
    {
        var handler = new GetOrderHandler(new OrderStore());

        Assert.Null(await handler.Handle(new GetOrder(Guid.NewGuid()), CancellationToken.None));
    }
}

public class ApiTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Create_get_cancel_roundtrip()
    {
        var client = factory.CreateClient();

        var created = await client.PostAsJsonAsync("/orders", new CreateOrder("BOOK-1", 2));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<Created>())!.Id;

        var order = await client.GetFromJsonAsync<OrderDto>($"/orders/{id}");
        Assert.Equal("Placed", order!.Status);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync($"/orders/{id}/cancel", null)).StatusCode);
        Assert.Equal("Cancelled", (await client.GetFromJsonAsync<OrderDto>($"/orders/{id}"))!.Status);
    }

    [Fact]
    public async Task Invalid_command_is_rejected_by_the_validation_behavior()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/orders", new CreateOrder("", 0));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Sku", body);
        Assert.Contains("Quantity", body);
    }

    [Fact]
    public async Task Cancelling_an_unknown_order_returns_404()
    {
        var response = await factory.CreateClient().PostAsync($"/orders/{Guid.NewGuid()}/cancel", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Sender_can_be_used_directly_from_DI()
    {
        using var scope = factory.Services.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var id = await sender.Send(new CreateOrder("PEN-9", 1));

        Assert.NotNull(await sender.Send(new GetOrder(id)));
    }

    private sealed record Created(Guid Id);
}
