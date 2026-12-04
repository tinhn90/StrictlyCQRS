using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;
using Microsoft.Extensions.DependencyInjection;
using Strictly.CQRS;

BenchmarkRunner.Run<SendBenchmarks>(args: args);

public sealed record StrictPing(int Value) : IQuery<int>;

public sealed class StrictPingHandler : IQueryHandler<StrictPing, int>
{
    public Task<int> Handle(StrictPing query, CancellationToken cancellationToken) => Task.FromResult(query.Value);
}

public sealed record MediatRPing(int Value) : MediatR.IRequest<int>;

public sealed class MediatRPingHandler : MediatR.IRequestHandler<MediatRPing, int>
{
    public Task<int> Handle(MediatRPing request, CancellationToken cancellationToken) => Task.FromResult(request.Value);
}

public sealed class StrictPassThrough<TRequest, TResponse> : Strictly.CQRS.IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public Task<TResponse> Handle(TRequest request, Strictly.CQRS.RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken) => next();
}

public sealed class MediatRPassThrough<TRequest, TResponse> : MediatR.IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public Task<TResponse> Handle(TRequest request, MediatR.RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken) => next();
}

[MemoryDiagnoser]
public class SendBenchmarks
{
    private IServiceScope _strictScope = null!;
    private IServiceScope _mediatRScope = null!;
    private ISender _strict = null!;
    private MediatR.ISender _mediatR = null!;

    [Params(0, 1)]
    public int Behaviors { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var strict = new ServiceCollection();
        strict.AddStrictlyCqrs(o =>
        {
            o.RegisterServicesFromAssemblyContaining<StrictPing>();
            if (Behaviors > 0) o.AddOpenBehavior(typeof(StrictPassThrough<,>));
        });
        _strictScope = strict.BuildServiceProvider().CreateScope();
        _strict = _strictScope.ServiceProvider.GetRequiredService<ISender>();

        var mediatR = new ServiceCollection();
        mediatR.AddMediatR(c =>
        {
            c.RegisterServicesFromAssemblyContaining<MediatRPing>();
            if (Behaviors > 0) c.AddOpenBehavior(typeof(MediatRPassThrough<,>));
        });
        _mediatRScope = mediatR.BuildServiceProvider().CreateScope();
        _mediatR = _mediatRScope.ServiceProvider.GetRequiredService<MediatR.ISender>();
    }

    [Benchmark(Baseline = true)]
    public Task<int> MediatR_Send() => _mediatR.Send(new MediatRPing(1));

    [Benchmark]
    public Task<int> Strictly_Send() => _strict.Send(new StrictPing(1));
}
