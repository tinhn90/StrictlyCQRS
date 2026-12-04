using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Shop.Application.Common;
using Shop.Application.Features.Orders;
using Strictly.CQRS;

namespace Shop.Tests;

public class ApiTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Create_get_cancel_roundtrip_with_cache_invalidation()
    {
        using var client = factory.CreateClient();

        using var created = await client.PostAsJsonAsync("/orders", new CreateOrder("BOOK-1", 2));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<CreatedOrder>())!.Id;

        // First read fills the cache.
        Assert.Equal(OrderStatus.Placed, (await client.GetFromJsonAsync<OrderDto>($"/orders/{id}"))!.Status);

        using var cancelled = await client.PostAsync(new Uri($"/orders/{id}/cancel", UriKind.Relative), null);
        Assert.Equal(HttpStatusCode.NoContent, cancelled.StatusCode);

        // CancelOrderHandler removed the cache entry, so the new status is visible.
        Assert.Equal(OrderStatus.Cancelled, (await client.GetFromJsonAsync<OrderDto>($"/orders/{id}"))!.Status);
    }

    [Fact]
    public async Task Invalid_command_returns_validation_problem()
    {
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/orders", new CreateOrder("", 0));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Sku", body, StringComparison.Ordinal);
        Assert.Contains("Quantity", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cancelling_an_unknown_order_returns_404()
    {
        using var client = factory.CreateClient();

        using var response = await client.PostAsync(new Uri($"/orders/{Guid.NewGuid()}/cancel", UriKind.Relative), null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task OpenApi_document_lists_the_endpoints()
    {
        using var client = factory.CreateClient();

        var document = await client.GetStringAsync(new Uri("/openapi/v1.json", UriKind.Relative));

        Assert.Contains("\"/orders\"", document, StringComparison.Ordinal);
        Assert.Contains("CreateOrder", document, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sender_can_be_used_directly_from_DI()
    {
        using var scope = factory.Services.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var id = await sender.Send(new CreateOrder("PEN-9", 1));

        Assert.NotNull(await sender.Send(new GetOrder(id)));
    }

    private sealed record CreatedOrder(Guid Id);
}
