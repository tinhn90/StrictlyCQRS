using Microsoft.CodeAnalysis;

namespace Strictly.CQRS.Analyzers
{
    internal enum HandlerKind
    {
        VoidCommand,
        Command,
        Query,
    }

    internal static class KnownTypes
    {
        public const string Namespace = "Strictly.CQRS";

        /// <summary>If <paramref name="iface"/> is one of the request handler interfaces, returns its kind, request and response.</summary>
        public static bool TryGetHandlerInterface(INamedTypeSymbol iface, out HandlerKind kind, out ITypeSymbol request, out ITypeSymbol? response)
        {
            kind = default;
            request = null!;
            response = null;
            if (!iface.IsGenericType || !IsInStrictlyNamespace(iface)) return false;

            switch (iface.OriginalDefinition.MetadataName)
            {
                case "ICommandHandler`1":
                    kind = HandlerKind.VoidCommand;
                    request = iface.TypeArguments[0];
                    return true;
                case "ICommandHandler`2":
                    kind = HandlerKind.Command;
                    request = iface.TypeArguments[0];
                    response = iface.TypeArguments[1];
                    return true;
                case "IQueryHandler`2":
                    kind = HandlerKind.Query;
                    request = iface.TypeArguments[0];
                    response = iface.TypeArguments[1];
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Counts the request interfaces (ICommand, ICommand&lt;T&gt;, IQuery&lt;T&gt;) a type implements, and whether it implements IRequest&lt;T&gt;.</summary>
        public static int CountRequestKinds(ITypeSymbol type, out bool implementsRequest)
        {
            implementsRequest = false;
            var count = 0;
            foreach (var iface in type.AllInterfaces)
            {
                if (!IsInStrictlyNamespace(iface)) continue;
                switch (iface.OriginalDefinition.MetadataName)
                {
                    case "ICommand":
                    case "ICommand`1":
                    case "IQuery`1":
                        count++;
                        break;
                    case "IRequest`1":
                        implementsRequest = true;
                        break;
                }
            }

            return count;
        }

        private static bool IsInStrictlyNamespace(INamedTypeSymbol type) =>
            type.ContainingNamespace?.ToDisplayString() == Namespace;
    }
}
