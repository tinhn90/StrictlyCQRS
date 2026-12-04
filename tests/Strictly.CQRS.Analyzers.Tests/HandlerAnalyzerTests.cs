namespace Strictly.CQRS.Analyzers.Tests;

public class HandlerAnalyzerTests
{
    private static (string, string) Usings => ("Usings.cs", "global using System; global using System.Threading; global using System.Threading.Tasks; global using Strictly.CQRS;");

    [Fact]
    public async Task Handler_in_the_same_file_as_its_request_is_fine()
    {
        var diagnostics = await CompilationHelper.RunAnalyzer(Usings, ("Order.cs", """
            namespace App;
            public sealed record CreateOrder : ICommand;
            public sealed class CreateOrderHandler : ICommandHandler<CreateOrder>
            {
                public Task Handle(CreateOrder command, CancellationToken cancellationToken) => Task.CompletedTask;
            }
            """));

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task STRICT001_handler_in_another_file()
    {
        var diagnostics = await CompilationHelper.RunAnalyzer(
            Usings,
            ("Request.cs", "namespace App; public sealed record CreateOrder : ICommand;"),
            ("Handler.cs", """
                namespace App;
                public sealed class CreateOrderHandler : ICommandHandler<CreateOrder>
                {
                    public Task Handle(CreateOrder command, CancellationToken cancellationToken) => Task.CompletedTask;
                }
                """));

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("STRICT001", diagnostic.Id);
        Assert.Equal("Handler.cs", diagnostic.Location.SourceTree!.FilePath);
        Assert.Contains("'CreateOrderHandler' handles 'CreateOrder'", diagnostic.GetMessage());
    }

    [Fact]
    public async Task STRICT001_is_not_reported_for_requests_from_other_assemblies()
    {
        // Unit lives in Strictly.CQRS.Abstractions; there is no source file to compare with.
        var diagnostics = await CompilationHelper.RunAnalyzer(Usings, ("N.cs", """
            namespace App;
            public sealed record Pinged : INotification;
            public sealed class PingedHandler : INotificationHandler<Pinged>
            {
                public Task Handle(Pinged notification, CancellationToken cancellationToken) => Task.CompletedTask;
            }
            """));

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task STRICT002_request_that_is_both_a_command_and_a_query()
    {
        var diagnostics = await CompilationHelper.RunAnalyzer(Usings, ("Bad.cs", "namespace App; public sealed record Bad : ICommand<int>, IQuery<int>;"));

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("STRICT002", diagnostic.Id);
        Assert.Contains("is both a command and a query", diagnostic.GetMessage());
    }

    [Fact]
    public async Task STRICT002_request_implementing_IRequest_directly()
    {
        var diagnostics = await CompilationHelper.RunAnalyzer(Usings, ("Bad.cs", "namespace App; public sealed record Bad : IRequest<int>;"));

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal("STRICT002", diagnostic.Id);
        Assert.Contains("implements IRequest<T> directly", diagnostic.GetMessage());
    }

    [Fact]
    public async Task STRICT003_request_with_two_handlers()
    {
        var diagnostics = await CompilationHelper.RunAnalyzer(Usings, ("Q.cs", """
            namespace App;
            public sealed record Q : IQuery<int>;
            public sealed class H1 : IQueryHandler<Q, int> { public Task<int> Handle(Q query, CancellationToken cancellationToken) => Task.FromResult(1); }
            public sealed class H2 : IQueryHandler<Q, int> { public Task<int> Handle(Q query, CancellationToken cancellationToken) => Task.FromResult(2); }
            """));

        Assert.Equal(2, diagnostics.Length);
        Assert.All(diagnostics, d => Assert.Equal("STRICT003", d.Id));
        Assert.Contains("App.H1, App.H2", diagnostics[0].GetMessage());
    }

    [Fact]
    public async Task Abstract_base_requests_are_fine()
    {
        var diagnostics = await CompilationHelper.RunAnalyzer(Usings, ("Base.cs", """
            namespace App;
            public abstract record AuditedCommand : ICommand;
            public sealed record Delete : AuditedCommand;
            public sealed class DeleteHandler : ICommandHandler<Delete> { public Task Handle(Delete command, CancellationToken cancellationToken) => Task.CompletedTask; }
            """));

        Assert.Empty(diagnostics);
    }
}
