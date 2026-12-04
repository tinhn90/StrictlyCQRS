using System.Collections.Concurrent;
using System.Text.Json.Serialization;

namespace Shop.Application.Common;

[JsonConverter(typeof(JsonStringEnumConverter<OrderStatus>))]
public enum OrderStatus
{
    Placed,
    Cancelled,
}

public sealed class Order
{
    public required Guid Id { get; init; }

    public required string Sku { get; init; }

    public required int Quantity { get; init; }

    public OrderStatus Status { get; set; } = OrderStatus.Placed;
}

public sealed record OrderDto(Guid Id, string Sku, int Quantity, OrderStatus Status)
{
    public static OrderDto From(Order order) => new(order.Id, order.Sku, order.Quantity, order.Status);
}

/// <summary>In-memory store so the sample runs without a database. Swap for EF Core in a real app.</summary>
public sealed class OrderStore
{
    private readonly ConcurrentDictionary<Guid, Order> _orders = new();

    public void Add(Order order) => _orders[order.Id] = order;

    public Order? Find(Guid id) => _orders.GetValueOrDefault(id);

    public IReadOnlyList<Order> All() => [.. _orders.Values.OrderBy(o => o.Sku, StringComparer.Ordinal)];
}
