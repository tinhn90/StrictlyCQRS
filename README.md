# Strictly.CQRS

A small, fast CQRS mediator for .NET 8 and .NET 9 with a MediatR-like API, and one extra:
**"Go to Definition" on `Send(...)` leads to the handler, not to the library.**

| Package | Use it in |
|---|---|
| `Strictly.CQRS.Abstractions` | Domain / Application projects: `ICommand`, `IQuery`, handlers, behaviors. Contains the source generator and analyzers. |
| `Strictly.CQRS` | The host (API, worker): `AddStrictlyCqrs`, the mediator, `LoggingBehavior`. |
| `Strictly.CQRS.FluentValidation` | Optional: validates requests with FluentValidation before the handler runs. |

```bash
dotnet add package Strictly.CQRS --prerelease
```

## Commands and queries

A request is **exactly one** command or one query, and has **exactly one** handler. Keep the request and its handler in the same file.

```csharp
using Strictly.CQRS;

public sealed record CreateOrder(string Sku, int Quantity) : ICommand<Guid>;

public sealed class CreateOrderHandler(AppDbContext db) : ICommandHandler<CreateOrder, Guid>
{
    public async Task<Guid> Handle(CreateOrder command, CancellationToken cancellationToken)
    {
        var order = new Order(command.Sku, command.Quantity);
        db.Orders.Add(order);
        await db.SaveChangesAsync(cancellationToken);
        return order.Id;
    }
}

public sealed record CancelOrder(Guid Id) : ICommand;                 // returns nothing
public sealed class CancelOrderHandler : ICommandHandler<CancelOrder> { /* Task Handle(...) */ }

public sealed record GetOrder(Guid Id) : IQuery<OrderDto?>;
public sealed class GetOrderHandler : IQueryHandler<GetOrder, OrderDto?> { /* ... */ }
```

## Registration

```csharp
builder.Services.AddStrictlyCqrs(o =>
{
    o.RegisterServicesFromAssemblyContaining<CreateOrder>();
    o.AddLoggingBehavior();                 // optional: durations, slow-request warnings
    o.AddValidationBehavior();              // optional: Strictly.CQRS.FluentValidation
    o.AddOpenBehavior(typeof(MyBehavior<,>));
});
```

- Registers `ISender`, `IPublisher` and `IMediator`, every handler (scoped by default) and the behaviors.
- **Fails at startup**, with one message listing every problem, when a command or query in the scanned assemblies has no handler,
  has two handlers, or is both a command and a query. Turn it off with `o.ValidateHandlers = false`.

## Sending

```csharp
app.MapPost("/orders", (CreateOrder cmd, ISender sender, CancellationToken ct) => sender.Send(cmd, ct));
```

### Go to Definition leads to the handler

`Strictly.CQRS.Abstractions` ships a source generator. For every handler in your project it generates a `Send` overload
taking the exact request type. The compiler picks it over the generic one, and its documentation links to the handler:

- **F12 / Go to Definition** on `Send` opens the handler's `Handle` method: the generated overload's declaration is
  mapped to it with `#line`, like Razor does. If your IDE ignores that mapping, F12 opens the generated overload, whose
  doc comment links to `CreateOrderHandler` (Ctrl+Click it).
- **Hover** over `Send`: the tooltip says *"handled by CreateOrderHandler"*, and the link is clickable.
- **F12 on the request type** (`CreateOrder`): the handler is right below, because of the same-file convention (STRICT001).

It works in Visual Studio, Rider and VS Code without any IDE extension.

## Notifications

```csharp
public sealed record OrderPlaced(Guid Id) : INotification;
public sealed class SendConfirmation : INotificationHandler<OrderPlaced> { /* ... */ }

await publisher.Publish(new OrderPlaced(id), ct);   // every handler, one after another
```

## Pipeline behaviors

```csharp
public sealed class TransactionBehavior<TRequest, TResponse>(AppDbContext db) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IBaseCommand   // commands only: queries skip this behavior
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var response = await next();
        await tx.CommitAsync(ct);
        return response;
    }
}
```

- Behaviors added with `AddOpenBehavior` run in the order added, the first outermost.
- Constrain `TRequest` to `IBaseCommand` or `IBaseQuery` to target commands or queries only; requests that do not meet a
  behavior's constraints simply skip it.
- Closed behaviors registered directly as `IPipelineBehavior<TRequest, TResponse>` run after the open ones.

## Analyzers

| Id | Severity | Rule |
|---|---|---|
| STRICT001 | Warning | Declare the handler in the same file as its request. |
| STRICT002 | Error | A request must be exactly one of `ICommand`, `ICommand<T>`, `IQuery<T>`. |
| STRICT003 | Error | A command or query must have exactly one handler. |

Change a severity in `.editorconfig`, for example `dotnet_diagnostic.STRICT001.severity = suggestion`.

## Coming from MediatR

| MediatR | Strictly.CQRS |
|---|---|
| `IRequest<T>` | `ICommand<T>` or `IQuery<T>` |
| `IRequest` | `ICommand` |
| `IRequestHandler<TRequest, T>` | `ICommandHandler<TCommand, T>` or `IQueryHandler<TQuery, T>` |
| `IRequestHandler<TRequest>` | `ICommandHandler<TCommand>` |
| `INotification`, `INotificationHandler<T>` | same |
| `IPipelineBehavior<TRequest, TResponse>` | same; `next()` takes no arguments |
| `services.AddMediatR(cfg => ...)` | `services.AddStrictlyCqrs(o => ...)` |
| `ISender.Send`, `IPublisher.Publish`, `IMediator` | same (`Send` is an extension method; mock `ISender.Dispatch` in tests) |

Not supported in 0.1: generic (open) handlers, stream requests, parallel notification publishing.


## Performance

BenchmarkDotNet, .NET 9, one query with a trivial handler (`benchmarks/`):

| Method | Behaviors | Mean | Allocated |
|---|---|---:|---:|
| MediatR 12.4.1 `Send` | 0 | 85.9 ns | 216 B |
| Strictly.CQRS `Send` | 0 | 76.1 ns | 104 B |
| MediatR 12.4.1 `Send` | 1 | 179.1 ns | 456 B |
| Strictly.CQRS `Send` | 1 | 145.9 ns | 328 B |

## Building

```bash
dotnet test -c Release
dotnet pack -c Release -o artifacts
```

Pushing a tag `vX.Y.Z` runs CI and publishes the packages to nuget.org with [Trusted Publishing](https://aka.ms/nuget/trusted-publishing): no API key is stored. It needs a trusted publishing policy on nuget.org for this repository and workflow `ci.yml`; the nuget.org username is set in the `NuGet/login` step.


## Sample

- `samples/Shop`: .NET 8 Web API using the published packages: commands, queries, notifications, validation,
  a commands-only behavior, and tests.
- `samples/Shop.Net9`: .NET 9 version with Central Package Management (`Directory.Packages.props`), `.editorconfig`
  enforced at build, HybridCache query caching behavior, OpenAPI, `IExceptionHandler` and TypedResults.

## License

MIT
