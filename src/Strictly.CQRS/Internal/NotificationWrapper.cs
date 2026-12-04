using Microsoft.Extensions.DependencyInjection;

namespace Strictly.CQRS.Internal;

internal abstract class NotificationWrapper
{
    public abstract Task Handle(INotification notification, IServiceProvider services, CancellationToken cancellationToken);
}

internal sealed class NotificationWrapper<TNotification> : NotificationWrapper
    where TNotification : INotification
{
    public override async Task Handle(INotification notification, IServiceProvider services, CancellationToken cancellationToken)
    {
        var typed = (TNotification)notification;
        foreach (var handler in services.GetServices<INotificationHandler<TNotification>>())
        {
            await handler.Handle(typed, cancellationToken).ConfigureAwait(false);
        }
    }
}
