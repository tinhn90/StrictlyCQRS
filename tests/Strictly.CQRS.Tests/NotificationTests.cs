using Microsoft.Extensions.DependencyInjection;

namespace Strictly.CQRS.Tests;

public static class Events
{
    public sealed record OrderPlaced(int Id) : INotification;

    public sealed class SendEmail(CallLog log) : INotificationHandler<OrderPlaced>
    {
        public Task Handle(OrderPlaced notification, CancellationToken cancellationToken)
        {
            log.Add("email:" + notification.Id);
            return Task.CompletedTask;
        }
    }

    public sealed class UpdateStock(CallLog log) : INotificationHandler<OrderPlaced>
    {
        public async Task Handle(OrderPlaced notification, CancellationToken cancellationToken)
        {
            await Task.Yield();
            log.Add("stock:" + notification.Id);
        }
    }

    public sealed record NobodyListens : INotification;
}

public class NotificationTests
{
    [Fact]
    public async Task Publish_calls_every_handler()
    {
        using var provider = TestHost.Build(typeof(Events));
        using var scope = provider.CreateScope();

        await scope.ServiceProvider.GetRequiredService<IPublisher>().Publish(new Events.OrderPlaced(5));

        var log = provider.GetRequiredService<CallLog>().Entries;
        Assert.Equal(2, log.Count);
        Assert.Contains("email:5", log);
        Assert.Contains("stock:5", log);
    }

    [Fact]
    public async Task Publish_without_handlers_completes()
    {
        using var provider = TestHost.Build(typeof(Events));
        using var scope = provider.CreateScope();

        await scope.ServiceProvider.GetRequiredService<IPublisher>().Publish(new Events.NobodyListens());

        Assert.Empty(provider.GetRequiredService<CallLog>().Entries);
    }

    [Fact]
    public async Task Publish_uses_the_runtime_type()
    {
        using var provider = TestHost.Build(typeof(Events));
        using var scope = provider.CreateScope();
        INotification notification = new Events.OrderPlaced(9);

        await scope.ServiceProvider.GetRequiredService<IMediator>().Publish(notification);

        Assert.Equal(2, provider.GetRequiredService<CallLog>().Entries.Count);
    }

    [Fact]
    public void Registering_twice_does_not_duplicate_notification_handlers()
    {
        var services = new ServiceCollection();
        services.AddSingleton<CallLog>();
        services.AddStrictlyCqrs(o => { o.RegisterServicesFromAssemblyContaining<Events.OrderPlaced>(); o.TypeFilter = t => t.DeclaringType == typeof(Events); });
        services.AddStrictlyCqrs(o => { o.RegisterServicesFromAssemblyContaining<Events.OrderPlaced>(); o.TypeFilter = t => t.DeclaringType == typeof(Events); });

        Assert.Equal(2, services.Count(d => d.ServiceType == typeof(INotificationHandler<Events.OrderPlaced>)));
    }
}
