using Microsoft.AspNetCore.Http.HttpResults;
using Shop.Application.Common;
using Shop.Application.Features.Orders;
using Strictly.CQRS;

namespace Shop.Api.Endpoints;

public static class OrderEndpoints
{
    public static IEndpointRouteBuilder MapOrderEndpoints(this IEndpointRouteBuilder app)
    {
        var orders = app.MapGroup("/orders").WithTags("Orders");

        orders.MapPost("/", CreateAsync).WithName("CreateOrder");
        orders.MapGet("/", ListAsync).WithName("ListOrders");
        orders.MapGet("/{id:guid}", GetAsync).WithName("GetOrder");
        orders.MapPost("/{id:guid}/cancel", CancelAsync).WithName("CancelOrder");

        return app;
    }

    // Put the cursor on Send and press F12: the generated overload links to CreateOrderHandler.
    private static async Task<Created<CreatedOrder>> CreateAsync(CreateOrder command, ISender sender, CancellationToken ct)
    {
        var id = await sender.Send(command, ct);
        return TypedResults.Created($"/orders/{id}", new CreatedOrder(id));
    }

    private static async Task<Ok<IReadOnlyList<OrderDto>>> ListAsync(ISender sender, CancellationToken ct) =>
        TypedResults.Ok(await sender.Send(new ListOrders(), ct));

    private static async Task<Results<Ok<OrderDto>, NotFound>> GetAsync(Guid id, ISender sender, CancellationToken ct) =>
        await sender.Send(new GetOrder(id), ct) is { } order ? TypedResults.Ok(order) : TypedResults.NotFound();

    private static async Task<NoContent> CancelAsync(Guid id, ISender sender, CancellationToken ct)
    {
        await sender.Send(new CancelOrder(id), ct);
        return TypedResults.NoContent();
    }

    public sealed record CreatedOrder(Guid Id);
}
