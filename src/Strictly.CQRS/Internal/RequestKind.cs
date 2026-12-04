namespace Strictly.CQRS.Internal;

internal enum RequestKindType
{
    VoidCommand,
    Command,
    Query,
}

internal readonly record struct RequestKind(RequestKindType Kind, Type ResponseType)
{
    /// <summary>Works out whether <paramref name="requestType"/> is a command or a query. A request must be exactly one of them.</summary>
    public static bool TryResolve(Type requestType, out RequestKind kind, out string? error)
    {
        var found = new List<RequestKind>(1);
        foreach (var iface in requestType.GetInterfaces())
        {
            if (iface == typeof(ICommand))
            {
                found.Add(new RequestKind(RequestKindType.VoidCommand, typeof(Unit)));
            }
            else if (iface.IsGenericType)
            {
                var definition = iface.GetGenericTypeDefinition();
                if (definition == typeof(ICommand<>))
                {
                    found.Add(new RequestKind(RequestKindType.Command, iface.GetGenericArguments()[0]));
                }
                else if (definition == typeof(IQuery<>))
                {
                    found.Add(new RequestKind(RequestKindType.Query, iface.GetGenericArguments()[0]));
                }
            }
        }

        if (found.Count == 1)
        {
            kind = found[0];
            error = null;
            return true;
        }

        kind = default;
        error = found.Count == 0
            ? $"{requestType} implements IRequest<T> directly. Implement exactly one of ICommand, ICommand<TResponse> or IQuery<TResponse>."
            : $"{requestType} implements {found.Count} request interfaces ({string.Join(", ", found.Select(Describe))}). A request must be exactly one command or one query.";
        return false;
    }

    /// <summary>The handler interface that handles <paramref name="requestType"/>.</summary>
    public Type HandlerInterface(Type requestType) => Kind switch
    {
        RequestKindType.VoidCommand => typeof(ICommandHandler<>).MakeGenericType(requestType),
        RequestKindType.Command => typeof(ICommandHandler<,>).MakeGenericType(requestType, ResponseType),
        _ => typeof(IQueryHandler<,>).MakeGenericType(requestType, ResponseType),
    };

    private static string Describe(RequestKind kind) => kind.Kind switch
    {
        RequestKindType.VoidCommand => "ICommand",
        RequestKindType.Command => $"ICommand<{kind.ResponseType.Name}>",
        _ => $"IQuery<{kind.ResponseType.Name}>",
    };
}
