namespace VyshMarket.Orders.Application.Models;

public static class OrderPagination
{
    public const int DefaultPageSize = 50;
    public const int MaximumPageSize = 100;
    public const int MaximumOffset = 1_000_000;

    public static bool IsValid(int limit, int offset) =>
        limit is >= 1 and <= MaximumPageSize && offset is >= 0 and <= MaximumOffset;
}
