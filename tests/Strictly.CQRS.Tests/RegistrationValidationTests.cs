using Microsoft.Extensions.DependencyInjection;

namespace Strictly.CQRS.Tests;

public static class MissingHandler
{
    public sealed record Orphan : ICommand;
}

#pragma warning disable STRICT003 // intentionally duplicated to test runtime validation
public static class DuplicateHandlers
{
    public sealed record Twice : IQuery<int>;

    public sealed class First : IQueryHandler<Twice, int>
    {
        public Task<int> Handle(Twice query, CancellationToken cancellationToken) => Task.FromResult(1);
    }

    public sealed class Second : IQueryHandler<Twice, int>
    {
        public Task<int> Handle(Twice query, CancellationToken cancellationToken) => Task.FromResult(2);
    }
}
#pragma warning restore STRICT003

#pragma warning disable STRICT002 // intentionally invalid to test runtime validation
public static class BothKinds
{
    public sealed record CommandAndQuery : ICommand<int>, IQuery<int>;

    public sealed class Handler : ICommandHandler<CommandAndQuery, int>
    {
        public Task<int> Handle(CommandAndQuery command, CancellationToken cancellationToken) => Task.FromResult(1);
    }
}
#pragma warning restore STRICT002

public class RegistrationValidationTests
{
    [Fact]
    public void Request_without_handler_fails_registration()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => TestHost.Build(typeof(MissingHandler)));

        Assert.Contains("Orphan", ex.Message);
        Assert.Contains("has no handler", ex.Message);
        Assert.Contains("ICommandHandler<Orphan>", ex.Message);
    }

    [Fact]
    public async Task Missing_handler_throws_at_send_when_validation_is_off()
    {
        using var provider = TestHost.Build(typeof(MissingHandler), o => o.ValidateHandlers = false);
        using var scope = provider.CreateScope();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => scope.ServiceProvider.GetRequiredService<ISender>().Send(new MissingHandler.Orphan()));

        Assert.Contains("No handler is registered", ex.Message);
        Assert.Contains("Orphan", ex.Message);
    }

    [Fact]
    public void Two_handlers_for_one_request_fail_registration()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => TestHost.Build(typeof(DuplicateHandlers)));

        Assert.Contains("more than one handler", ex.Message);
        Assert.Contains("First", ex.Message);
        Assert.Contains("Second", ex.Message);
    }

    [Fact]
    public void Request_that_is_both_command_and_query_fails_registration()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => TestHost.Build(typeof(BothKinds)));

        Assert.Contains("exactly one command or one query", ex.Message);
    }

    [Fact]
    public void AddOpenBehavior_rejects_closed_or_unrelated_types()
    {
        var options = new StrictlyCqrsOptions();

        Assert.Throws<ArgumentException>(() => options.AddOpenBehavior(typeof(List<>)));
        Assert.Throws<ArgumentException>(() => options.AddOpenBehavior(typeof(Dictionary<,>)));
        Assert.Throws<ArgumentException>(() => options.AddOpenBehavior(typeof(string)));
    }
}
