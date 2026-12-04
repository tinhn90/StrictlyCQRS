using Microsoft.Extensions.Logging;
using Strictly.CQRS;

namespace Shop.Application.Features.Orders;

/// <summary>A notification: any number of handlers, run one after another.</summary>
public sealed record OrderPlaced(Guid Id, string Sku) : INotification;

public sealed class SendConfirmationEmail(ILogger<SendConfirmationEmail> logger) : INotificationHandler<OrderPlaced>
{
    public Task Handle(OrderPlaced notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);
        logger.LogInformation("Email: order {OrderId} ({Sku}) confirmed", notification.Id, notification.Sku);
        return Task.CompletedTask;
    }
}

public sealed class ReserveStock(ILogger<ReserveStock> logger) : INotificationHandler<OrderPlaced>
{
    public Task Handle(OrderPlaced notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);
        logger.LogInformation("Stock reserved for {Sku}", notification.Sku);
        return Task.CompletedTask;
    }
}
