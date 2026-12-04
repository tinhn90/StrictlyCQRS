using System.Collections.Concurrent;

namespace Strictly.CQRS.Internal;

/// <summary>
/// Per-container state: the ordered open behaviors, the handler found for each request, and the wrapper cache.
/// The cache means reflection runs once per request type; later sends only do dictionary lookups and DI resolution.
/// </summary>
internal sealed class StrictlyCqrsRegistry
{
    private readonly List<Type> _openBehaviors = new();
    private readonly ConcurrentDictionary<Type, object> _requestWrappers = new();
    private readonly ConcurrentDictionary<Type, NotificationWrapper> _notificationWrappers = new();

    /// <summary>Request type to handler implementation type, filled by assembly scanning.</summary>
    public Dictionary<Type, Type> RequestHandlers { get; } = new();

    public IReadOnlyList<Type> OpenBehaviors => _openBehaviors;

    public void AddOpenBehavior(Type openBehaviorType)
    {
        if (!_openBehaviors.Contains(openBehaviorType)) _openBehaviors.Add(openBehaviorType);
    }

    public RequestWrapper<TResponse> GetRequestWrapper<TResponse>(Type requestType)
    {
        var wrapper = _requestWrappers.GetOrAdd(requestType, static (type, registry) => registry.CreateRequestWrapper(type), this);
        return (RequestWrapper<TResponse>)wrapper;
    }

    public NotificationWrapper GetNotificationWrapper(Type notificationType) =>
        _notificationWrappers.GetOrAdd(
            notificationType,
            static type => (NotificationWrapper)Activator.CreateInstance(typeof(NotificationWrapper<>).MakeGenericType(type))!);

    /// <summary>Closes every open behavior over (request, response), skipping those whose constraints the request does not meet.</summary>
    public Type[] CloseBehaviors(Type requestType, Type responseType)
    {
        var closed = new List<Type>(_openBehaviors.Count);
        foreach (var open in _openBehaviors)
        {
            if (TryMakeGenericType(open, requestType, responseType, out var behavior)) closed.Add(behavior);
        }

        return closed.ToArray();
    }

    private object CreateRequestWrapper(Type requestType)
    {
        if (!RequestKind.TryResolve(requestType, out var kind, out var error))
        {
            throw new InvalidOperationException(error);
        }

        var wrapperType = kind.Kind switch
        {
            RequestKindType.VoidCommand => typeof(VoidCommandWrapper<>).MakeGenericType(requestType),
            RequestKindType.Command => typeof(CommandWrapper<,>).MakeGenericType(requestType, kind.ResponseType),
            _ => typeof(QueryWrapper<,>).MakeGenericType(requestType, kind.ResponseType),
        };

        return Activator.CreateInstance(wrapperType, this)!;
    }

    private static bool TryMakeGenericType(Type open, Type requestType, Type responseType, out Type closed)
    {
        try
        {
            closed = open.MakeGenericType(requestType, responseType);
            return true;
        }
        catch (ArgumentException)
        {
            // The request or response does not satisfy the behavior's generic constraints.
            closed = null!;
            return false;
        }
    }
}
