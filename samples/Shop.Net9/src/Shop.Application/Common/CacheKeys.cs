namespace Shop.Application.Common;

public static class CacheKeys
{
    public const string OrderList = "orders:list";

    public static string Order(Guid id) => $"orders:{id}";
}
