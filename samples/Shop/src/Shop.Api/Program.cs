using FluentValidation;
using Shop.Application;
using Shop.Application.Common;
using Shop.Application.Orders;
using Strictly.CQRS;
using Strictly.CQRS.FluentValidation;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<OrderStore>();
builder.Services.AddValidatorsFromAssemblyContaining<CreateOrder>();
builder.Services.AddStrictlyCqrs(o =>
{
    o.RegisterServicesFromAssemblyContaining<CreateOrder>();
    o.AddLoggingBehavior(TimeSpan.FromMilliseconds(200)); // outermost: times everything below
    o.AddValidationBehavior();                            // rejects invalid requests before the handler
    o.AddOpenBehavior(typeof(AuditBehavior<,>));          // commands only
});

var app = builder.Build();

// Map exceptions to HTTP status codes.
app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (ValidationException ex)
    {
        await Results.ValidationProblem(ex.Errors.GroupBy(e => e.PropertyName)
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray())).ExecuteAsync(context);
    }
    catch (NotFoundException ex)
    {
        await Results.Problem(ex.Message, statusCode: StatusCodes.Status404NotFound).ExecuteAsync(context);
    }
});

var orders = app.MapGroup("/orders");

// Put the cursor on Send and press F12: the generated overload links to CreateOrderHandler.
orders.MapPost("/", async (CreateOrder command, ISender sender, CancellationToken ct) =>
{
    var id = await sender.Send(command, ct);
    return Results.Created($"/orders/{id}", new { id });
});

orders.MapGet("/", async (ISender sender, CancellationToken ct) =>
    Results.Ok(await sender.Send(new ListOrders(), ct)));

orders.MapGet("/{id:guid}", async (Guid id, ISender sender, CancellationToken ct) =>
    await sender.Send(new GetOrder(id), ct) is { } order ? Results.Ok(order) : Results.NotFound());

orders.MapPost("/{id:guid}/cancel", async (Guid id, ISender sender, CancellationToken ct) =>
{
    await sender.Send(new CancelOrder(id), ct);
    return Results.NoContent();
});

app.Run();

public partial class Program;
