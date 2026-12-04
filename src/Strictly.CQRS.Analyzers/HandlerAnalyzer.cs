using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Strictly.CQRS.Analyzers
{
    /// <summary>Checks the Strictly.CQRS conventions for requests and handlers.</summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class HandlerAnalyzer : DiagnosticAnalyzer
    {
        private const string Category = "Strictly.CQRS";

        /// <summary>STRICT001: the handler is declared in a different file than its request.</summary>
        public static readonly DiagnosticDescriptor HandlerInDifferentFile = new(
            id: "STRICT001",
            title: "Declare the handler in the same file as its request",
            messageFormat: "'{0}' handles '{1}', which is declared in another file; declare them in the same file so Go to Definition on the request shows its handler",
            category: Category,
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            description: "Keeping a command or query and its handler in one file makes the handler one Go to Definition away from every place the request is used. Lower the severity in .editorconfig with dotnet_diagnostic.STRICT001.severity = none if your layout differs.");

        /// <summary>STRICT002: a request is not exactly one command or one query.</summary>
        public static readonly DiagnosticDescriptor RequestKind = new(
            id: "STRICT002",
            title: "A request must be exactly one command or one query",
            messageFormat: "'{0}' {1}; implement exactly one of ICommand, ICommand<TResponse> or IQuery<TResponse>",
            category: Category,
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        /// <summary>STRICT003: a request has more than one handler.</summary>
        public static readonly DiagnosticDescriptor DuplicateHandler = new(
            id: "STRICT003",
            title: "A command or query must have exactly one handler",
            messageFormat: "'{0}' is handled by more than one handler: {1}",
            category: Category,
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            customTags: WellKnownDiagnosticTags.CompilationEnd);

        /// <inheritdoc />
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
            ImmutableArray.Create(HandlerInDifferentFile, RequestKind, DuplicateHandler);

        /// <inheritdoc />
        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(start =>
            {
                if (start.Compilation.GetTypeByMetadataName("Strictly.CQRS.IBaseRequest") is null) return;

                var handlersByRequest = new ConcurrentDictionary<ITypeSymbol, ConcurrentBag<INamedTypeSymbol>>(SymbolEqualityComparer.Default);
                start.RegisterSymbolAction(ctx => AnalyzeType(ctx, handlersByRequest), SymbolKind.NamedType);
                start.RegisterCompilationEndAction(end =>
                {
                    foreach (var pair in handlersByRequest)
                    {
                        var handlers = pair.Value.Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default).OrderBy(h => h.ToDisplayString()).ToList();
                        if (handlers.Count < 2) continue;
                        var names = string.Join(", ", handlers.Select(h => h.ToDisplayString()));
                        foreach (var handler in handlers)
                        {
                            end.ReportDiagnostic(Diagnostic.Create(DuplicateHandler, handler.Locations.FirstOrDefault(), pair.Key.ToDisplayString(), names));
                        }
                    }
                });
            });
        }

        private static void AnalyzeType(SymbolAnalysisContext context, ConcurrentDictionary<ITypeSymbol, ConcurrentBag<INamedTypeSymbol>> handlersByRequest)
        {
            var type = (INamedTypeSymbol)context.Symbol;
            if (type.TypeKind is not (TypeKind.Class or TypeKind.Struct)) return;

            CheckRequestKind(context, type);
            if (type.IsAbstract) return;

            foreach (var iface in type.AllInterfaces)
            {
                if (!KnownTypes.TryGetHandlerInterface(iface, out _, out var request, out _)) continue;

                handlersByRequest.GetOrAdd(request, _ => new ConcurrentBag<INamedTypeSymbol>()).Add(type);
                CheckSameFile(context, type, request);
            }
        }

        private static void CheckRequestKind(SymbolAnalysisContext context, INamedTypeSymbol type)
        {
            var kinds = KnownTypes.CountRequestKinds(type, out var implementsRequest);
            string? problem = null;
            if (kinds > 1) problem = "is both a command and a query, or more than one command or query";
            else if (kinds == 0 && implementsRequest && !type.IsAbstract) problem = "implements IRequest<T> directly";
            if (problem is null) return;

            var location = type.Locations.FirstOrDefault();
            context.ReportDiagnostic(Diagnostic.Create(RequestKind, location, type.Name, problem));
        }

        private static void CheckSameFile(SymbolAnalysisContext context, INamedTypeSymbol handler, ITypeSymbol request)
        {
            var requestTrees = new HashSet<SyntaxTree>(request.DeclaringSyntaxReferences.Select(r => r.SyntaxTree));
            if (requestTrees.Count == 0) return; // declared in another assembly

            var handlerTrees = handler.DeclaringSyntaxReferences.Select(r => r.SyntaxTree);
            if (handlerTrees.Any(requestTrees.Contains)) return;

            context.ReportDiagnostic(Diagnostic.Create(HandlerInDifferentFile, handler.Locations.FirstOrDefault(), handler.Name, request.Name));
        }
    }
}
