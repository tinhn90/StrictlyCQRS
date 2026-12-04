namespace Strictly.CQRS;

/// <summary>A notification (event) published to zero or more handlers.</summary>
public interface INotification
{
}

/// <summary>Handles a notification. Several handlers may exist for one notification type.</summary>
/// <typeparam name="TNotification">The notification type.</typeparam>
public interface INotificationHandler<in TNotification>
    where TNotification : INotification
{
    /// <summary>Handles the notification.</summary>
    Task Handle(TNotification notification, CancellationToken cancellationToken);
}
