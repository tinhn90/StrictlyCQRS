using Microsoft.Extensions.DependencyInjection;

namespace Strictly.CQRS.Tests;

public static class Basic
{
    public sealed record Ping(string Message) : ICommand;

    public sealed class PingHandler(CallLog log) : ICommandHandler<Ping>
    {
        public Task Handle(Ping command, CancellationToken cancellationToken)
        {
            log.Add("ping:" + command.Message);
            return Task.CompletedTask;
        }
    }

    public sealed record CreateOrder(string Sku, int Quantity) : ICommand<Guid>;

    public sealed class CreateOrderHandler : ICommandHandler<CreateOrder, Guid>
    {
        public static readonly Guid Id = Guid.Parse("8d1c3f4e-6a1b-4c1e-9a6e-2f6f2b7f9a01");

        public Task<Guid> Handle(CreateOrder command, CancellationToken cancellationToken) => Task.FromResult(Id);
    }

    public sealed record GetTotal(int A, int B) : IQuery<int>;

    public sealed class GetTotalHandler : IQueryHandler<GetTotal, int>
    {
        public Task<int> Handle(GetTotal query, CancellationToken cancellationToken) => Task.FromResult(query.A + query.B);
    }

    public sealed record WaitForCancel : IQuery<bool>;

    public sealed class WaitForCancelHandler : IQueryHandler<WaitForCancel, bool>
    {
        public Task<bool> Handle(WaitForCancel query, CancellationToken cancellationToken) => Task.FromResult(cancellationToken.IsCancellationRequested);
    }

    public record struct StructQuery(int Value) : IQuery<int>;

    public sealed class StructQueryHandler : IQueryHandler<StructQuery, int>
    {
        public Task<int> Handle(StructQuery query, CancellationToken cancellationToken) => Task.FromResult(query.Value * 2);
    }

    /// <summary>Scoped dependency, to check handlers are resolved from the caller's scope.</summary>
    public sealed class ScopeId
    {
        public Guid Value { get; } = Guid.NewGuid();
    }

    public sealed record GetScopeId : IQuery<Guid>;

    public sealed class GetScopeIdHandler(ScopeId scopeId) : IQueryHandler<GetScopeId, Guid>
    {
        public Task<Guid> Handle(GetScopeId query, CancellationToken cancellationToken) => Task.FromResult(scopeId.Value);
    }
}

public class DispatchTests
{
    private static ServiceProvider Build() => TestHost.Build(typeof(Basic), services: s => s.AddScoped<Basic.ScopeId>());

    [Fact]
    public async Task Void_command_reaches_its_handler()
    {
        using var provider = Build();
        using var scope = provider.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var result = await sender.Send(new Basic.Ping("hi"));

        Assert.Equal(Unit.Value, result);
        Assert.Equal(new[] { "ping:hi" }, provider.GetRequiredService<CallLog>().Entries);
    }

    [Fact]
    public async Task Command_returns_the_handler_response()
    {
        using var provider = Build();
        using var scope = provider.CreateScope();

        var id = await scope.ServiceProvider.GetRequiredService<ISender>().Send(new Basic.CreateOrder("A1", 2));

        Assert.Equal(Basic.CreateOrderHandler.Id, id);
    }

    [Fact]
    public async Task Query_returns_the_handler_response()
    {
        using var provider = Build();
        using var scope = provider.CreateScope();

        var total = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new Basic.GetTotal(2, 3));

        Assert.Equal(5, total);
    }

    [Fact]
    public async Task Struct_requests_are_supported()
    {
        using var provider = Build();
        using var scope = provider.CreateScope();

        Assert.Equal(42, await scope.ServiceProvider.GetRequiredService<ISender>().Send(new Basic.StructQuery(21)));
    }

    [Fact]
    public async Task Request_typed_as_interface_is_dispatched_by_runtime_type()
    {
        using var provider = Build();
        using var scope = provider.CreateScope();
        IRequest<int> request = new Basic.GetTotal(1, 1);

        Assert.Equal(2, await scope.ServiceProvider.GetRequiredService<ISender>().Send(request));
    }

    [Fact]
    public async Task Cancellation_token_reaches_the_handler()
    {
        using var provider = Build();
        using var scope = provider.CreateScope();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.True(await scope.ServiceProvider.GetRequiredService<ISender>().Send(new Basic.WaitForCancel(), cts.Token));
    }

    [Fact]
    public async Task Handlers_are_resolved_from_the_callers_scope()
    {
        using var provider = Build();
        using var scope1 = provider.CreateScope();
        using var scope2 = provider.CreateScope();

        var a1 = await scope1.ServiceProvider.GetRequiredService<ISender>().Send(new Basic.GetScopeId());
        var a2 = await scope1.ServiceProvider.GetRequiredService<ISender>().Send(new Basic.GetScopeId());
        var b = await scope2.ServiceProvider.GetRequiredService<ISender>().Send(new Basic.GetScopeId());

        Assert.Equal(a1, a2);
        Assert.NotEqual(a1, b);
    }

    [Fact]
    public async Task Null_request_throws()
    {
        using var provider = Build();
        using var scope = provider.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        await Assert.ThrowsAsync<ArgumentNullException>(() => sender.Send<int>(null!));
    }

    [Fact]
    public async Task Many_concurrent_sends_share_the_wrapper_cache_safely()
    {
        using var provider = Build();
        var tasks = Enumerable.Range(0, 200).Select(async i =>
        {
            using var scope = provider.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<ISender>().Send(new Basic.GetTotal(i, 1));
        });

        var results = await Task.WhenAll(tasks);

        Assert.Equal(Enumerable.Range(1, 200), results.OrderBy(x => x));
    }

    [Fact]
    public void Registering_the_same_assembly_twice_does_not_duplicate_handlers()
    {
        var services = new ServiceCollection();
        services.AddSingleton<CallLog>();
        services.AddScoped<Basic.ScopeId>();
        Action<StrictlyCqrsOptions> configure = o =>
        {
            o.RegisterServicesFromAssemblyContaining<Basic.Ping>();
            o.TypeFilter = t => t.DeclaringType == typeof(Basic);
        };

        services.AddStrictlyCqrs(configure);
        services.AddStrictlyCqrs(configure);

        Assert.Single(services, d => d.ServiceType == typeof(ICommandHandler<Basic.Ping>));
        Assert.Single(services, d => d.ServiceType == typeof(IMediator));
    }

    [Fact]
    public void ISender_IPublisher_and_IMediator_are_registered()
    {
        using var provider = Build();
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<ISender>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IPublisher>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IMediator>());
    }
}
