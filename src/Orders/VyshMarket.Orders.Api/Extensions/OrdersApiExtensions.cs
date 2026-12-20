using Microsoft.EntityFrameworkCore;
using VyshMarket.Orders.Application.Abstractions;
using VyshMarket.Orders.Application.Services;
using VyshMarket.Orders.Infrastructure;
using VyshMarket.Orders.Infrastructure.Persistence;

namespace VyshMarket.Orders.Api.Extensions;

public static class OrdersApiExtensions
{
    public static IServiceCollection AddOrdersApi(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen();
        services.AddScoped<IOrderService, OrderService>();
        services.AddOrdersInfrastructure(configuration);

        return services;
    }

    public static async Task InitializeOrdersDatabaseAsync(this WebApplication app)
    {
        const int attempts = 20;

        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            try
            {
                await using var scope = app.Services.CreateAsyncScope();
                var dbContext = scope.ServiceProvider.GetRequiredService<OrdersDbContext>();
                await dbContext.Database.EnsureCreatedAsync();
                await dbContext.Database.ExecuteSqlRawAsync(
                    """
                    DO $$
                    BEGIN
                        IF NOT EXISTS (
                            SELECT 1
                            FROM pg_constraint
                            WHERE conname = 'ck_orders_amount_range'
                                AND conrelid = 'orders'::regclass
                        ) THEN
                            ALTER TABLE orders
                            ADD CONSTRAINT ck_orders_amount_range CHECK ("Amount" >= 0.01 AND "Amount" <= 1000000000);
                        END IF;
                    END $$;
                    """);
                await dbContext.Database.ExecuteSqlRawAsync(
                    """
                    DO $$
                    BEGIN
                        IF NOT EXISTS (
                            SELECT 1
                            FROM pg_constraint
                            WHERE conname = 'ck_orders_status_valid'
                                AND conrelid = 'orders'::regclass
                        ) THEN
                            ALTER TABLE orders
                            ADD CONSTRAINT ck_orders_status_valid
                            CHECK ("Status" IN ('New', 'Finished', 'Cancelled'));
                        END IF;
                    END $$;
                    """);
                app.Logger.LogInformation("Orders database is ready.");
                return;
            }
            catch (Exception exception) when (attempt < attempts)
            {
                app.Logger.LogWarning(
                    exception,
                    "Orders database is not ready (attempt {Attempt}/{Attempts}).",
                    attempt,
                    attempts);
                await Task.Delay(TimeSpan.FromSeconds(2));
            }
        }
    }

    public static IEndpointRouteBuilder MapOrdersHealthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/health/live", () => Results.Ok(new { status = "Healthy", service = "Orders Service" }));
        endpoints.MapGet("/health/ready", CheckReadiness);
        return endpoints;
    }

    private static async Task<IResult> CheckReadiness(
        OrdersDbContext dbContext,
        CancellationToken cancellationToken)
    {
        try
        {
            var isDatabaseReady = await dbContext.Database.CanConnectAsync(cancellationToken);
            if (isDatabaseReady)
            {
                return Results.Ok(new { status = "Ready", database = "Available" });
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return Results.Problem(
                title: "Orders database is unavailable.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        return Results.Problem(
            title: "Orders database is unavailable.",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}
