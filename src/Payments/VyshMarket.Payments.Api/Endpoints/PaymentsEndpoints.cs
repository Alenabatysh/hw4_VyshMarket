using Microsoft.AspNetCore.Mvc;
using VyshMarket.Payments.Api.Contracts;
using VyshMarket.Payments.Application.Abstractions;
using VyshMarket.Payments.Application.Services;

namespace VyshMarket.Payments.Api.Endpoints;

public static class PaymentsEndpoints
{
    public static IEndpointRouteBuilder MapPaymentsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var accounts = endpoints.MapGroup("/api/payments/accounts").WithTags("Payments");

        accounts.MapPost("", CreateAccount)
            .WithName("CreateAccount")
            .Produces<AccountBalanceResponse>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status409Conflict);

        accounts.MapPost("/deposit", DepositToAccount)
            .WithName("DepositToAccount")
            .Produces<DepositResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status409Conflict);

        accounts.MapGet("/balance", GetBalance)
            .WithName("GetBalance")
            .Produces<AccountBalanceResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound);

        return endpoints;
    }

    private static async Task<IResult> CreateAccount(
        [FromHeader(Name = "X-User-Id")] string? userIdHeader,
        IPaymentsAccountService service,
        CancellationToken cancellationToken)
    {
        if (!TryNormalizeUserId(userIdHeader, out var userId))
        {
            return InvalidUserId();
        }

        var result = await service.CreateAccountAsync(userId, cancellationToken);
        if (!result.Succeeded)
        {
            return Results.Conflict(new { error = result.ErrorCode, message = result.ErrorMessage });
        }

        if (result.Balance is null)
        {
            throw new InvalidOperationException("Successful account creation must return the created account.");
        }

        return Results.Created(
            "/api/payments/accounts/balance",
            MapBalance(result.Balance));
    }

    private static async Task<IResult> DepositToAccount(
        [FromHeader(Name = "X-User-Id")] string? userIdHeader,
        DepositRequest? request,
        IPaymentsAccountService service,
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

        var result = await service.DepositAsync(userId, request.Amount, cancellationToken);
        if (!result.Succeeded)
        {
            var statusCode = result.ErrorCode switch
            {
                "ACCOUNT_NOT_FOUND" => StatusCodes.Status404NotFound,
                "BALANCE_LIMIT_EXCEEDED" => StatusCodes.Status409Conflict,
                _ => StatusCodes.Status400BadRequest
            };

            return Results.Json(
                new { error = result.ErrorCode, message = result.ErrorMessage },
                statusCode: statusCode);
        }

        return Results.Ok(new DepositResponse(
            userId,
            request.Amount,
            "RUB",
            "DEPOSITED"));
    }

    private static async Task<IResult> GetBalance(
        [FromHeader(Name = "X-User-Id")] string? userIdHeader,
        IPaymentsAccountService service,
        CancellationToken cancellationToken)
    {
        if (!TryNormalizeUserId(userIdHeader, out var userId))
        {
            return InvalidUserId();
        }

        var balance = await service.GetBalanceAsync(userId, cancellationToken);
        return balance is null
            ? Results.NotFound(new { error = "ACCOUNT_NOT_FOUND" })
            : Results.Ok(MapBalance(balance));
    }

    private static AccountBalanceResponse MapBalance(AccountBalance balance) => new(
        balance.UserId,
        balance.Balance,
        "RUB",
        balance.UpdatedAtUtc);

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
