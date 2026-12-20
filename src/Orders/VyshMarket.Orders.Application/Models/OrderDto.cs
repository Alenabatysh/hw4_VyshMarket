namespace VyshMarket.Orders.Application.Models;

public sealed record OrderDto(
    Guid Id,
    string UserId,
    decimal Amount,
    string Description,
    string Status,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);
