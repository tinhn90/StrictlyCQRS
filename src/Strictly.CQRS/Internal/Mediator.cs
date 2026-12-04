namespace Strictly.CQRS.Internal;

internal sealed class Mediator : IMediator
{
    private readonly IServiceProvider _services;
    private readonly StrictlyCqrsRegistry _registry;

    public Mediator(IServiceProvider services, StrictlyCqrsRegistry registry)
    {
        _services = services;
        _registry = registry;
    }

    public Task<TResponse> Dispatch<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return _registry.GetRequestWrapper<TResponse>(request.GetType()).Handle(request, _services, cancellationToken);
    }

    public Task Publish<TNotification>(TNotification notification, CancellationToken cancellationToken = default)
        where TNotification : INotification
    {
        ArgumentNullException.ThrowIfNull(notification);
        return _registry.GetNotificationWrapper(notification.GetType()).Handle(notification, _services, cancellationToken);
    }
}
