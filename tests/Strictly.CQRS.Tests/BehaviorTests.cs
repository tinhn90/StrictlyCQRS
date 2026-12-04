using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Strictly.CQRS.FluentValidation;

namespace Strictly.CQRS.Tests;

public static class Pipeline
{
    public sealed record DoWork(int Value) : ICommand<int>;

    public sealed class DoWorkHandler(CallLog log) : ICommandHandler<DoWork, int>
    {
        public Task<int> Handle(DoWork command, CancellationToken cancellationToken)
        {
            log.Add("handler");
            return Task.FromResult(command.Value);
        }
    }

    public sealed record Fire : ICommand;

    public sealed class FireHandler(CallLog log) : ICommandHandler<Fire>
    {
        public Task Handle(Fire command, CancellationToken cancellationToken)
        {
            log.Add("handler");
            return Task.CompletedTask;
        }
    }

    public sealed record Read : IQuery<string>;

    public sealed class ReadHandler(CallLog log) : IQueryHandler<Read, string>
    {
        public Task<string> Handle(Read query, CancellationToken cancellationToken)
        {
            log.Add("handler");
            return Task.FromResult("data");
        }
    }

    public sealed record Slow : IQuery<int>;

    public sealed class SlowHandler : IQueryHandler<Slow, int>
    {
        public async Task<int> Handle(Slow query, CancellationToken cancellationToken)
        {
            await Task.Delay(30, cancellationToken);
            return 1;
        }
    }

    public sealed record Register(string Email) : ICommand<int>;

    public sealed class RegisterHandler(CallLog log) : ICommandHandler<Register, int>
    {
        public Task<int> Handle(Register command, CancellationToken cancellationToken)
        {
            log.Add("handler");
            return Task.FromResult(1);
        }
    }

    public sealed class RegisterValidator : AbstractValidator<Register>
    {
        public RegisterValidator() => RuleFor(x => x.Email).NotEmpty().EmailAddress();
    }
}

public sealed class OuterBehavior<TRequest, TResponse>(CallLog log) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        log.Add("outer:before");
        var response = await next();
        log.Add("outer:after");
        return response;
    }
}

public sealed class InnerBehavior<TRequest, TResponse>(CallLog log) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        log.Add("inner:before");
        var response = await next();
        log.Add("inner:after");
        return response;
    }
}

public sealed class CommandOnlyBehavior<TRequest, TResponse>(CallLog log) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IBaseCommand
{
    public Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        log.Add("command-only");
        return next();
    }
}

public sealed class QueryOnlyBehavior<TRequest, TResponse>(CallLog log) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IBaseQuery
{
    public Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        log.Add("query-only");
        return next();
    }
}

public sealed class ShortCircuitBehavior : IPipelineBehavior<Pipeline.DoWork, int>
{
    public Task<int> Handle(Pipeline.DoWork request, RequestHandlerDelegate<int> next, CancellationToken cancellationToken) =>
        request.Value < 0 ? Task.FromResult(-1) : next();
}

public sealed class ClosedBehavior(CallLog log) : IPipelineBehavior<Pipeline.DoWork, int>
{
    public Task<int> Handle(Pipeline.DoWork request, RequestHandlerDelegate<int> next, CancellationToken cancellationToken)
    {
        log.Add("closed");
        return next();
    }
}

public class BehaviorTests
{
    private static async Task<(T Result, IReadOnlyList<string> Log)> Run<T>(IRequest<T> request, Action<StrictlyCqrsOptions>? configure = null, Action<IServiceCollection>? services = null)
    {
        using var provider = TestHost.Build(typeof(Pipeline), configure, services);
        using var scope = provider.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<ISender>().Send(request);
        return (result, provider.GetRequiredService<CallLog>().Entries);
    }

    [Fact]
    public async Task Behaviors_run_in_registration_order_first_outermost()
    {
        var (result, log) = await Run(new Pipeline.DoWork(7), o => o.AddOpenBehavior(typeof(OuterBehavior<,>)).AddOpenBehavior(typeof(InnerBehavior<,>)));

        Assert.Equal(7, result);
        Assert.Equal(new[] { "outer:before", "inner:before", "handler", "inner:after", "outer:after" }, log);
    }

    [Fact]
    public async Task Behaviors_wrap_void_commands()
    {
        var (_, log) = await Run(new Pipeline.Fire(), o => o.AddOpenBehavior(typeof(OuterBehavior<,>)));

        Assert.Equal(new[] { "outer:before", "handler", "outer:after" }, log);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Constrained_behaviors_only_apply_to_matching_requests(bool sendCommand)
    {
        Action<StrictlyCqrsOptions> configure = o => o.AddOpenBehavior(typeof(CommandOnlyBehavior<,>)).AddOpenBehavior(typeof(QueryOnlyBehavior<,>));

        var log = sendCommand
            ? (await Run(new Pipeline.DoWork(1), configure)).Log
            : (await Run(new Pipeline.Read(), configure)).Log;

        Assert.Equal(sendCommand ? new[] { "command-only", "handler" } : new[] { "query-only", "handler" }, log);
    }

    [Fact]
    public async Task Constrained_behaviors_apply_to_void_commands()
    {
        var (_, log) = await Run(new Pipeline.Fire(), o => o.AddOpenBehavior(typeof(CommandOnlyBehavior<,>)).AddOpenBehavior(typeof(QueryOnlyBehavior<,>)));

        Assert.Equal(new[] { "command-only", "handler" }, log);
    }

    [Fact]
    public async Task A_behavior_can_short_circuit_the_handler()
    {
        var (result, log) = await Run(new Pipeline.DoWork(-5), services: s => s.AddTransient<IPipelineBehavior<Pipeline.DoWork, int>, ShortCircuitBehavior>());

        Assert.Equal(-1, result);
        Assert.Empty(log);
    }

    [Fact]
    public async Task Closed_behaviors_registered_in_DI_run_after_open_behaviors()
    {
        var (_, log) = await Run(
            new Pipeline.DoWork(1),
            o => o.AddOpenBehavior(typeof(OuterBehavior<,>)),
            s => s.AddTransient<IPipelineBehavior<Pipeline.DoWork, int>, ClosedBehavior>());

        Assert.Equal(new[] { "outer:before", "closed", "handler", "outer:after" }, log);
    }

    [Fact]
    public async Task Validation_behavior_rejects_invalid_requests_before_the_handler()
    {
        using var provider = TestHost.Build(
            typeof(Pipeline),
            o => o.AddValidationBehavior(),
            s => s.AddValidatorsFromAssemblyContaining<Pipeline.RegisterValidator>(ServiceLifetime.Scoped, filter: r => r.ValidatorType == typeof(Pipeline.RegisterValidator)));
        using var scope = provider.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();

        var ex = await Assert.ThrowsAsync<ValidationException>(() => sender.Send(new Pipeline.Register("not-an-email")));
        Assert.Contains(ex.Errors, e => e.PropertyName == "Email");
        Assert.Empty(provider.GetRequiredService<CallLog>().Entries);

        Assert.Equal(1, await sender.Send(new Pipeline.Register("a@b.com")));
        Assert.Equal(new[] { "handler" }, provider.GetRequiredService<CallLog>().Entries);
    }

    [Fact]
    public async Task Validation_behavior_passes_requests_without_validators()
    {
        var (result, _) = await Run(new Pipeline.DoWork(3), o => o.AddValidationBehavior());

        Assert.Equal(3, result);
    }

    [Fact]
    public async Task Logging_behavior_warns_about_slow_requests()
    {
        var sink = new ListLoggerProvider();
        await Run(
            new Pipeline.Slow(),
            o => o.AddLoggingBehavior(TimeSpan.FromMilliseconds(1)),
            s => s.AddLogging(b => b.SetMinimumLevel(LogLevel.Debug).AddProvider(sink)));

        Assert.Contains(sink.Messages, m => m.Level == LogLevel.Warning && m.Text.StartsWith("Slow request: Slow took", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Logging_behavior_logs_fast_requests_at_debug()
    {
        var sink = new ListLoggerProvider();
        await Run(
            new Pipeline.Read(),
            o => o.AddLoggingBehavior(TimeSpan.FromMinutes(1)),
            s => s.AddLogging(b => b.SetMinimumLevel(LogLevel.Debug).AddProvider(sink)));

        Assert.Contains(sink.Messages, m => m.Level == LogLevel.Debug && m.Text.StartsWith("Handled Read in", StringComparison.Ordinal));
    }
}

internal sealed class ListLoggerProvider : ILoggerProvider
{
    private readonly List<(LogLevel Level, string Text)> _messages = new();

    public IReadOnlyList<(LogLevel Level, string Text)> Messages
    {
        get { lock (_messages) return _messages.ToArray(); }
    }

    public ILogger CreateLogger(string categoryName) => new ListLogger(this);

    public void Dispose()
    {
    }

    private sealed class ListLogger(ListLoggerProvider provider) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (provider._messages) provider._messages.Add((logLevel, formatter(state, exception)));
        }
    }
}
