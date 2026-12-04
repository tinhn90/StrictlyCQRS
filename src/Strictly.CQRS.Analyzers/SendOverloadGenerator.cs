using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Strictly.CQRS.Analyzers
{
    /// <summary>
    /// For every command/query handler in the project, generates a <c>Send</c> extension overload taking the exact request type.
    /// It is more specific than the library's generic <c>Send</c>, so the compiler picks it, and its documentation links to the
    /// handler: "Go to Definition" or the tooltip on <c>Send</c> leads to the handler instead of the library.
    /// </summary>
    [Generator(LanguageNames.CSharp)]
    public sealed class SendOverloadGenerator : IIncrementalGenerator
    {
        private static readonly string GeneratorVersion = typeof(SendOverloadGenerator).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

        private static readonly SymbolDisplayFormat TypeFormat = SymbolDisplayFormat.FullyQualifiedFormat
            .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

        /// <inheritdoc />
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            var handlers = context.SyntaxProvider
                .CreateSyntaxProvider(
                    static (node, _) => node is TypeDeclarationSyntax { BaseList: not null } and (ClassDeclarationSyntax or RecordDeclarationSyntax),
                    static (ctx, ct) => Transform(ctx, ct))
                .Where(static models => !models.IsDefaultOrEmpty)
                .SelectMany(static (models, _) => models)
                .Collect();

            var enabled = context.CompilationProvider
                .Select(static (compilation, _) => compilation.GetTypeByMetadataName("Strictly.CQRS.ISender") is not null);

            context.RegisterSourceOutput(handlers.Combine(enabled), static (spc, pair) =>
            {
                if (!pair.Right) return;

                // A partial handler is seen once per declaration, and two handlers may claim the same request
                // (reported by STRICT003): generate one overload per request.
                var seenHints = new HashSet<string>(StringComparer.Ordinal);
                foreach (var model in pair.Left.OrderBy(m => m.RequestFullName, StringComparer.Ordinal).ThenBy(m => m.HandlerCref, StringComparer.Ordinal))
                {
                    if (!seenHints.Add(model.HintName)) continue;
                    spc.AddSource(model.HintName, SourceText.From(Render(model), Encoding.UTF8));
                }
            });
        }

        private static ImmutableArray<SendModel> Transform(GeneratorSyntaxContext ctx, System.Threading.CancellationToken ct)
        {
            if (ctx.SemanticModel.GetDeclaredSymbol(ctx.Node, ct) is not INamedTypeSymbol handler) return ImmutableArray<SendModel>.Empty;
            if (handler.IsAbstract || handler.IsGenericType) return ImmutableArray<SendModel>.Empty;

            var compilation = ctx.SemanticModel.Compilation;
            var builder = ImmutableArray.CreateBuilder<SendModel>();
            foreach (var iface in handler.AllInterfaces)
            {
                if (!KnownTypes.TryGetHandlerInterface(iface, out var kind, out var request, out var response)) continue;
                if (request is not INamedTypeSymbol requestType) continue;
                if (requestType.IsGenericType || HasGenericContainer(requestType)) continue;

                var accessibility = EffectiveAccessibility(requestType);
                if (response is not null) accessibility = Min(accessibility, EffectiveAccessibility(response));
                if (accessibility is Accessibility.Private or Accessibility.Protected or Accessibility.ProtectedAndInternal or Accessibility.NotApplicable) continue;
                if (!compilation.IsSymbolAccessibleWithin(requestType, compilation.Assembly)) continue;

                var ns = requestType.ContainingNamespace is { IsGlobalNamespace: false } n ? n.ToDisplayString() : string.Empty;
                var flatName = FlatName(requestType);
                var className = flatName + "StrictlySendExtensions";
                builder.Add(new SendModel(
                    HintName: (ns.Length == 0 ? string.Empty : ns + ".") + className + ".g.cs",
                    Namespace: ns,
                    ClassName: className,
                    Modifier: accessibility == Accessibility.Public ? "public" : "internal",
                    RequestFullName: requestType.ToDisplayString(TypeFormat),
                    ResponseFullName: response?.ToDisplayString(TypeFormat) ?? "global::Strictly.CQRS.Unit",
                    HandlerCref: handler.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
                    HandlerName: handler.Name,
                    KindText: kind == HandlerKind.Query ? "query" : "command",
                    HandleLocation: HandleMethodLocation(handler, iface)));
            }

            return builder.ToImmutable();
        }

        private static string Render(SendModel m)
        {
            var sb = new StringBuilder();
            sb.AppendLine("// <auto-generated>");
            sb.Append("//     Strictly.CQRS: Send overload for ").Append(Plain(m.RequestFullName)).Append(", handled by ").Append(Plain(m.HandlerCref)).AppendLine(".");
            sb.AppendLine("// </auto-generated>");
            sb.AppendLine("#nullable enable");
            sb.AppendLine();
            var indent = string.Empty;
            if (m.Namespace.Length > 0)
            {
                sb.Append("namespace ").AppendLine(m.Namespace);
                sb.AppendLine("{");
                indent = "    ";
            }

            sb.Append(indent).Append("/// <summary><c>Send</c> overload for <see cref=\"").Append(m.RequestFullName).Append("\"/>, handled by <see cref=\"").Append(m.HandlerCref).AppendLine("\"/>.</summary>");
            sb.Append(indent).AppendLine("[global::System.CodeDom.Compiler.GeneratedCode(\"Strictly.CQRS\", \"" + GeneratorVersion + "\")]");
            sb.Append(indent).AppendLine("[global::System.Diagnostics.DebuggerNonUserCode]");
            sb.Append(indent).Append(m.Modifier).Append(" static class ").AppendLine(m.ClassName);
            sb.Append(indent).AppendLine("{");
            sb.Append(indent).Append("    /// <summary>Sends the ").Append(m.KindText).Append(" to <see cref=\"").Append(m.HandlerCref).AppendLine("\"/>.</summary>");
            sb.Append(indent).Append("    /// <param name=\"sender\">The sender.</param>").AppendLine();
            sb.Append(indent).Append("    /// <param name=\"request\">The ").Append(m.KindText).AppendLine(".</param>");
            sb.Append(indent).AppendLine("    /// <param name=\"cancellationToken\">The cancellation token.</param>");
            sb.Append(indent).Append("    /// <returns>The response of <see cref=\"").Append(m.HandlerCref).AppendLine("\"/>.</returns>");

            var declaration = indent + "    public static global::System.Threading.Tasks.Task<" + m.ResponseFullName +
                "> Send(this global::Strictly.CQRS.ISender sender, " + m.RequestFullName +
                " request, global::System.Threading.CancellationToken cancellationToken = default)";

            // Map the declaration of Send to the handler's Handle method, the way Razor maps generated code back to .razor
            // files: "Go to Definition" on Send then opens the handler instead of this file.
            if (m.HandleLocation is { } h)
            {
                var sendColumn = declaration.IndexOf("> Send(", StringComparison.Ordinal) + 3; // 1-based column of "Send"
                sb.Append("#line (").Append(h.StartLine).Append(", ").Append(h.StartColumn).Append(") - (")
                  .Append(h.EndLine).Append(", ").Append(h.EndColumn).Append(") ").Append(sendColumn)
                  .Append(" \"").Append(h.Path).AppendLine("\"");
            }

            sb.AppendLine(declaration);
            if (m.HandleLocation is not null) sb.AppendLine("#line hidden");

            sb.Append(indent).Append("        => (sender ?? throw new global::System.ArgumentNullException(nameof(sender))).Dispatch<")
              .Append(m.ResponseFullName).AppendLine(">(request, cancellationToken);");
            if (m.HandleLocation is not null) sb.AppendLine("#line default");
            sb.Append(indent).AppendLine("}");
            if (m.Namespace.Length > 0) sb.AppendLine("}");
            return sb.ToString();
        }

        private static string Plain(string fullyQualified) => fullyQualified.Replace("global::", string.Empty);

        private static SourceSpan? HandleMethodLocation(INamedTypeSymbol handler, INamedTypeSymbol handlerInterface)
        {
            var interfaceMethod = handlerInterface.GetMembers("Handle").OfType<IMethodSymbol>().FirstOrDefault();
            if (interfaceMethod is null) return null;
            var implementation = handler.FindImplementationForInterfaceMember(interfaceMethod) as IMethodSymbol;
            var location = implementation?.Locations.FirstOrDefault(l => l.IsInSource);
            if (location is null || location.SourceTree is not { FilePath.Length: > 0 }) return null;

            var path = location.SourceTree.FilePath;
            if (path.IndexOf('"') >= 0 || path.IndexOf('\n') >= 0) return null;

            var span = location.GetLineSpan();
            return new SourceSpan(
                path,
                span.StartLinePosition.Line + 1,
                span.StartLinePosition.Character + 1,
                span.EndLinePosition.Line + 1,
                span.EndLinePosition.Character + 1);
        }

        private static bool HasGenericContainer(INamedTypeSymbol type)
        {
            for (var t = type.ContainingType; t is not null; t = t.ContainingType)
            {
                if (t.IsGenericType) return true;
            }

            return false;
        }

        private static string FlatName(INamedTypeSymbol type)
        {
            var parts = new List<string>();
            for (ISymbol? t = type; t is INamedTypeSymbol named; t = named.ContainingType) parts.Insert(0, named.Name);
            return string.Join("_", parts);
        }

        private static Accessibility EffectiveAccessibility(ITypeSymbol type)
        {
            switch (type)
            {
                case IArrayTypeSymbol array:
                    return EffectiveAccessibility(array.ElementType);
                case ITypeParameterSymbol:
                    return Accessibility.Public;
                case IPointerTypeSymbol pointer:
                    return EffectiveAccessibility(pointer.PointedAtType);
                case INamedTypeSymbol named:
                    var result = Accessibility.Public;
                    for (INamedTypeSymbol? t = named; t is not null; t = t.ContainingType) result = Min(result, t.DeclaredAccessibility);
                    foreach (var argument in named.TypeArguments) result = Min(result, EffectiveAccessibility(argument));
                    return result;
                default:
                    return Accessibility.Public;
            }
        }

        private static Accessibility Min(Accessibility a, Accessibility b) => Rank(a) <= Rank(b) ? a : b;

        private static int Rank(Accessibility a) => a switch
        {
            Accessibility.Public => 5,
            Accessibility.Internal => 4,
            Accessibility.ProtectedOrInternal => 4,
            Accessibility.Protected => 2,
            Accessibility.ProtectedAndInternal => 2,
            Accessibility.Private => 1,
            _ => 0,
        };

        private sealed record SendModel(
            string HintName,
            string Namespace,
            string ClassName,
            string Modifier,
            string RequestFullName,
            string ResponseFullName,
            string HandlerCref,
            string HandlerName,
            string KindText,
            SourceSpan? HandleLocation);

        /// <summary>Where the handler's Handle method for one request is declared, as #line wants it (1-based).</summary>
        private sealed record SourceSpan(string Path, int StartLine, int StartColumn, int EndLine, int EndColumn);
    }
}
