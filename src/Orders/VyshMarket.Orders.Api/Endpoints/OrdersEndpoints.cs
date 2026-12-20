using Microsoft.AspNetCore.Mvc;
using VyshMarket.Orders.Api.Contracts;
using VyshMarket.Orders.Application.Abstractions;
using VyshMarket.Orders.Application.Models;

namespace VyshMarket.Orders.Api.Endpoints;

public static class OrdersEndpoints
{
    public static IEndpointRouteBuilder MapOrdersEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var orders = endpoints.MapGroup("/api/orders").WithTags("Orders");

        orders.MapPost("", CreateOrder)
            .WithName("CreateOrder")
            .Produces<OrderDto>(StatusCodes.Status202Accepted)
            .Produces(StatusCodes.Status400BadRequest);

        orders.MapGet("", GetOrders)
            .WithName("GetOrders")
            .Produces<IReadOnlyList<OrderDto>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest);

        orders.MapGet("/{id:guid}", GetOrderById)
            .WithName("GetOrderById")
            .Produces<OrderDto>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound);

        return endpoints;
    }

    private static async Task<IResult> CreateOrder(
        [FromHeader(Name = "X-User-Id")] string? userIdHeader,
        CreateOrderRequest? request,
        IOrderService service,
        CancellationToken cancellationToken)
    {
        if (!TryNormalizeUserId(userIdHeader, out var userId))
        {
            return InvalidUserId();
        }

        if (request is null)
        {
            return Results.BadRequest(new { error = "INVALID_REQUEST", message = "A JSON request body is required." });
        }

        try
        {
            var order = await service.CreateAsync(
                userId,
                request.Amount,
                request.Description ?? string.Empty,
                cancellationToken);
            return Results.Accepted($"/api/orders/{order.Id}", order);
        }
        catch (ArgumentException exception)
        {
            return Results.BadRequest(new { error = "INVALID_ORDER", message = exception.Message });
        }
    }

    private static async Task<IResult> GetOrders(
        [FromHeader(Name = "X-User-Id")] string? userIdHeader,
        IOrderService service,
        CancellationToken cancellationToken,
        [FromQuery] int limit = OrderPagination.DefaultPageSize,
        [FromQuery] int offset = 0)
    {
        if (!TryNormalizeUserId(userIdHeader, out var userId))
        {
            return InvalidUserId();
        }

        if (!OrderPagination.IsValid(limit, offset))
        {
            return Results.BadRequest(new
            {
                error = "INVALID_PAGINATION",
                message =
                    $"Limit must be between 1 and {OrderPagination.MaximumPageSize}; " +
                    $"offset must be between 0 and {OrderPagination.MaximumOffset}."
            });
        }

        var orders = await service.GetAllAsync(userId, limit, offset, cancellationToken);
        return Results.Ok(orders);
    }

    private static async Task<IResult> GetOrderById(
        Guid id,
        [FromHeader(Name = "X-User-Id")] string? userIdHeader,
        IOrderService service,
        CancellationToken cancellationToken)
    {
        if (!TryNormalizeUserId(userIdHeader, out var userId))
        {
            return InvalidUserId();
        }

        var order = await service.GetByIdAsync(id, userId, cancellationToken);
        return order is null ? Results.NotFound(new { error = "ORDER_NOT_FOUND" }) : Results.Ok(order);
    }

    private static IResult InvalidUserId() => Results.BadRequest(new
    {
        error = "INVALID_USER_ID",
        message = "Header X-User-Id must contain between 1 and 128 printable characters."
    });

    private static bool TryNormalizeUserId(string? headerValue, out string userId)
    {
        userId = headerValue?.Trim() ?? string.Empty;
        return userId.Length is > 0 and <= 128 && !userId.Any(char.IsControl);
    }
}
