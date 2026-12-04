using Microsoft.CodeAnalysis;

namespace Strictly.CQRS.Analyzers.Tests;

public class SendOverloadGeneratorTests
{
    private const string Orders = """
        using Strictly.CQRS;
        namespace App.Orders;

        public sealed record CreateOrder(string Sku) : ICommand<int>;

        public sealed class CreateOrderHandler : ICommandHandler<CreateOrder, int>
        {
            public Task<int> Handle(CreateOrder command, CancellationToken cancellationToken) => Task.FromResult(1);
        }

        public sealed record CancelOrder(int Id) : ICommand;

        public sealed class CancelOrderHandler : ICommandHandler<CancelOrder>
        {
            public Task Handle(CancelOrder command, CancellationToken cancellationToken) => Task.CompletedTask;
        }

        public sealed record GetOrder(int Id) : IQuery<string?>;

        public sealed class GetOrderHandler : IQueryHandler<GetOrder, string?>
        {
            public Task<string?> Handle(GetOrder query, CancellationToken cancellationToken) => Task.FromResult<string?>(null);
        }
        """;

    private const string Caller = """
        using Strictly.CQRS;
        using App.Orders;
        namespace App.Api;

        public static class Endpoints
        {
            public static async Task Run(ISender sender)
            {
                int id = await sender.Send(new CreateOrder("A1"));
                Unit unit = await sender.Send(new CancelOrder(id));
                string? name = await sender.Send(new GetOrder(id));
            }
        }
        """;

    private static readonly string[] SystemUsings = { "global using System;", "global using System.Threading;", "global using System.Threading.Tasks;" };
    private static (string, string) Usings => ("Usings.cs", string.Join("\n", SystemUsings));

    [Fact]
    public void Generates_one_overload_per_request_and_the_project_compiles_cleanly()
    {
        var run = CompilationHelper.RunGenerator(Usings, ("Orders.cs", Orders), ("Caller.cs", Caller));

        Assert.Empty(run.GeneratorDiagnostics);
        Assert.Empty(CompilationHelper.Problems(run.Compilation));
        Assert.Equal(
            new[] { "App.Orders.CancelOrderStrictlySendExtensions.g.cs", "App.Orders.CreateOrderStrictlySendExtensions.g.cs", "App.Orders.GetOrderStrictlySendExtensions.g.cs" },
            run.HintNames.OrderBy(n => n));
    }

    [Theory]
    [InlineData(0, "CreateOrderStrictlySendExtensions")]
    [InlineData(1, "CancelOrderStrictlySendExtensions")]
    [InlineData(2, "GetOrderStrictlySendExtensions")]
    public void Send_binds_to_the_generated_overload(int callIndex, string expectedClass)
    {
        var run = CompilationHelper.RunGenerator(Usings, ("Orders.cs", Orders), ("Caller.cs", Caller));

        var target = run.SendTarget("Caller.cs", callIndex);

        Assert.Equal(expectedClass, target.ContainingType.Name);
    }

    [Fact]
    public void Generated_documentation_links_to_the_handler()
    {
        var run = CompilationHelper.RunGenerator(Usings, ("Orders.cs", Orders), ("Caller.cs", Caller));

        var text = run.GeneratedText("CreateOrderStrictlySendExtensions.g.cs");
        Assert.Contains("handled by <see cref=\"global::App.Orders.CreateOrderHandler\"/>", text);
        Assert.Contains("public static class CreateOrderStrictlySendExtensions", text);
        Assert.Contains("Task<int> Send(this global::Strictly.CQRS.ISender sender, global::App.Orders.CreateOrder request", text);

        var target = run.SendTarget("Caller.cs");
        var xml = target.GetDocumentationCommentXml();
        Assert.Contains("T:App.Orders.CreateOrderHandler", xml);
    }

    [Theory]
    [InlineData(0, "public Task<int> Handle(CreateOrder command")]
    [InlineData(1, "public Task Handle(CancelOrder command")]
    [InlineData(2, "public Task<string?> Handle(GetOrder query")]
    public void Go_to_definition_on_Send_lands_on_the_handlers_Handle_method(int callIndex, string handleLine)
    {
        var run = CompilationHelper.RunGenerator(Usings, ("Orders.cs", Orders), ("Caller.cs", Caller));

        var target = run.SendTarget("Caller.cs", callIndex);
        var mapped = target.Locations.Single().GetMappedLineSpan();

        Assert.True(mapped.HasMappedPath);
        Assert.Equal("Orders.cs", mapped.Path);
        var lines = Orders.Split('\n');
        var expectedLine = Array.FindIndex(lines, l => l.Contains(handleLine, StringComparison.Ordinal));
        Assert.Equal(expectedLine, mapped.StartLinePosition.Line);
        Assert.Equal(lines[expectedLine].IndexOf("Handle(", StringComparison.Ordinal), mapped.StartLinePosition.Character);
    }

    [Fact]
    public void Explicit_interface_implementations_are_mapped_too()
    {
        const string source = """
            using Strictly.CQRS;
            namespace App;
            public sealed record A : IQuery<int>;
            public sealed class AHandler : IQueryHandler<A, int>
            {
                Task<int> IQueryHandler<A, int>.Handle(A query, CancellationToken cancellationToken) => Task.FromResult(1);
            }
            public static class Use
            {
                public static Task<int> Run(ISender sender) => sender.Send(new A());
            }
            """;

        var run = CompilationHelper.RunGenerator(Usings, ("A.cs", source));

        Assert.Empty(CompilationHelper.Problems(run.Compilation));
        var mapped = run.SendTarget("A.cs").Locations.Single().GetMappedLineSpan();
        Assert.Equal("A.cs", mapped.Path);
        Assert.Equal(5, mapped.StartLinePosition.Line);
    }

    [Fact]
    public void Void_commands_return_unit()
    {
        var run = CompilationHelper.RunGenerator(Usings, ("Orders.cs", Orders), ("Caller.cs", Caller));

        Assert.Contains("Task<global::Strictly.CQRS.Unit> Send(", run.GeneratedText("CancelOrderStrictlySendExtensions.g.cs"));
    }

    [Fact]
    public void Nullable_response_types_are_kept()
    {
        var run = CompilationHelper.RunGenerator(Usings, ("Orders.cs", Orders), ("Caller.cs", Caller));

        Assert.Contains("Task<string?> Send(", run.GeneratedText("GetOrderStrictlySendExtensions.g.cs"));
    }

    [Fact]
    public void Internal_requests_get_internal_overloads()
    {
        const string source = """
            using Strictly.CQRS;
            namespace App;
            internal sealed record Secret : IQuery<int>;
            internal sealed class SecretHandler : IQueryHandler<Secret, int>
            {
                public Task<int> Handle(Secret query, CancellationToken cancellationToken) => Task.FromResult(1);
            }
            internal static class Use
            {
                public static Task<int> Run(ISender sender) => sender.Send(new Secret());
            }
            """;

        var run = CompilationHelper.RunGenerator(Usings, ("Secret.cs", source));

        Assert.Empty(CompilationHelper.Problems(run.Compilation));
        Assert.Contains("internal static class SecretStrictlySendExtensions", run.GeneratedText("SecretStrictlySendExtensions.g.cs"));
        Assert.Equal("SecretStrictlySendExtensions", run.SendTarget("Secret.cs").ContainingType.Name);
    }

    [Fact]
    public void Nested_vertical_slice_requests_are_supported()
    {
        const string source = """
            using Strictly.CQRS;
            namespace App.Features;
            public static class CreateUser
            {
                public sealed record Command(string Name) : ICommand<Guid>;
                public sealed class Handler : ICommandHandler<Command, Guid>
                {
                    public Task<Guid> Handle(Command command, CancellationToken cancellationToken) => Task.FromResult(Guid.Empty);
                }
            }
            public static class Use
            {
                public static Task<Guid> Run(ISender sender) => sender.Send(new CreateUser.Command("x"));
            }
            """;

        var run = CompilationHelper.RunGenerator(Usings, ("CreateUser.cs", source));

        Assert.Empty(CompilationHelper.Problems(run.Compilation));
        Assert.Contains("handled by <see cref=\"global::App.Features.CreateUser.Handler\"/>", run.GeneratedText("CreateUser_CommandStrictlySendExtensions.g.cs"));
        Assert.Equal("CreateUser_CommandStrictlySendExtensions", run.SendTarget("CreateUser.cs").ContainingType.Name);
    }

    [Fact]
    public void Requests_in_the_global_namespace_are_supported()
    {
        const string source = """
            using Strictly.CQRS;
            public sealed record Ping : ICommand;
            public sealed class PingHandler : ICommandHandler<Ping>
            {
                public Task Handle(Ping command, CancellationToken cancellationToken) => Task.CompletedTask;
            }
            public static class Use
            {
                public static Task<Unit> Run(ISender sender) => sender.Send(new Ping());
            }
            """;

        var run = CompilationHelper.RunGenerator(Usings, ("Ping.cs", source));

        Assert.Empty(CompilationHelper.Problems(run.Compilation));
        Assert.Equal("PingStrictlySendExtensions", run.SendTarget("Ping.cs").ContainingType.Name);
    }

    [Fact]
    public void Handler_with_explicit_interface_implementation_and_several_requests()
    {
        const string source = """
            using Strictly.CQRS;
            namespace App;
            public sealed record A : IQuery<int>;
            public sealed record B : IQuery<int>;
            public sealed class Both : IQueryHandler<A, int>, IQueryHandler<B, int>
            {
                Task<int> IQueryHandler<A, int>.Handle(A query, CancellationToken cancellationToken) => Task.FromResult(1);
                public Task<int> Handle(B query, CancellationToken cancellationToken) => Task.FromResult(2);
            }
            public static class Use
            {
                public static async Task Run(ISender sender) { await sender.Send(new A()); await sender.Send(new B()); }
            }
            """;

        var run = CompilationHelper.RunGenerator(Usings, ("Both.cs", source));

        Assert.Empty(CompilationHelper.Problems(run.Compilation));
        Assert.Equal("AStrictlySendExtensions", run.SendTarget("Both.cs", 0).ContainingType.Name);
        Assert.Equal("BStrictlySendExtensions", run.SendTarget("Both.cs", 1).ContainingType.Name);
    }

    [Fact]
    public void Partial_handlers_and_duplicate_handlers_generate_a_single_overload()
    {
        const string source = """
            using Strictly.CQRS;
            namespace App;
            public sealed record Q : IQuery<int>;
            public sealed partial class H1 : IQueryHandler<Q, int> { }
            public sealed partial class H1 { public Task<int> Handle(Q query, CancellationToken cancellationToken) => Task.FromResult(1); }
            public sealed class H2 : IQueryHandler<Q, int> { public Task<int> Handle(Q query, CancellationToken cancellationToken) => Task.FromResult(2); }
            """;

        var run = CompilationHelper.RunGenerator(Usings, ("Q.cs", source));

        Assert.Empty(CompilationHelper.Problems(run.Compilation));
        Assert.Single(run.HintNames);
    }

    [Fact]
    public void Nothing_is_generated_without_handlers()
    {
        var run = CompilationHelper.RunGenerator(Usings, ("Empty.cs", "namespace App; public sealed class Nothing { }"));

        Assert.Empty(run.HintNames);
    }

    [Fact]
    public void Generic_handlers_are_skipped()
    {
        const string source = """
            using Strictly.CQRS;
            namespace App;
            public sealed record Q : IQuery<int>;
            public sealed class Generic<T> : IQueryHandler<Q, int> { public Task<int> Handle(Q query, CancellationToken cancellationToken) => Task.FromResult(1); }
            """;

        var run = CompilationHelper.RunGenerator(Usings, ("Q.cs", source));

        Assert.Empty(run.HintNames);
        Assert.Empty(CompilationHelper.Problems(run.Compilation));
    }
}
