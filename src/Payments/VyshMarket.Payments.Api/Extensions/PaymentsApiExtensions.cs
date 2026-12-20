using Microsoft.EntityFrameworkCore;
using VyshMarket.Payments.Application.Abstractions;
using VyshMarket.Payments.Application.Services;
using VyshMarket.Payments.Infrastructure;
using VyshMarket.Payments.Infrastructure.Persistence;

namespace VyshMarket.Payments.Api.Extensions;

public static class PaymentsApiExtensions
{
    public static IServiceCollection AddPaymentsApi(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen();
        services.AddScoped<IPaymentsAccountService, PaymentsAccountService>();
        services.AddPaymentsInfrastructure(configuration);

        return services;
    }

    public static async Task InitializePaymentsDatabaseAsync(this WebApplication app)
    {
        const int attempts = 20;

        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            try
            {
                await using var scope = app.Services.CreateAsyncScope();
                var dbContext = scope.ServiceProvider.GetRequiredService<PaymentsDbContext>();
                await dbContext.Database.EnsureCreatedAsync();
                await dbContext.Database.ExecuteSqlRawAsync(
                    """
                    DO $$
                    BEGIN
                        IF NOT EXISTS (
                            SELECT 1
                            FROM pg_constraint
                            WHERE conname = 'ck_accounts_balance_nonnegative'
                                AND conrelid = 'accounts'::regclass
                        ) THEN
                            ALTER TABLE accounts
                            ADD CONSTRAINT ck_accounts_balance_nonnegative CHECK ("Balance" >= 0);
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
                            WHERE conname = 'ck_payment_transactions_amount_range'
                                AND conrelid = 'payment_transactions'::regclass
                        ) THEN
                            ALTER TABLE payment_transactions
                            ADD CONSTRAINT ck_payment_transactions_amount_range
                            CHECK ("Amount" >= 0.01 AND "Amount" <= 1000000000);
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
                            WHERE conname = 'ck_payment_transactions_status_failure_reason'
                                AND conrelid = 'payment_transactions'::regclass
                        ) THEN
                            ALTER TABLE payment_transactions
                            ADD CONSTRAINT ck_payment_transactions_status_failure_reason
                            CHECK (
                                ("Status" = 'Succeeded' AND "FailureReason" IS NULL) OR
                                ("Status" = 'Failed' AND "FailureReason" IS NOT NULL)
                            );
                        END IF;
                    END $$;
                    """);
                app.Logger.LogInformation("Payments database is ready.");
                return;
            }
            catch (Exception exception) when (attempt < attempts)
            {
                app.Logger.LogWarning(
                    exception,
                    "Payments database is not ready (attempt {Attempt}/{Attempts}).",
                    attempt,
                    attempts);
                await Task.Delay(TimeSpan.FromSeconds(2));
            }
        }
    }

    public static IEndpointRouteBuilder MapPaymentsHealthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/health/live", () => Results.Ok(new { status = "Healthy", service = "Payments Service" }));
        endpoints.MapGet("/health/ready", CheckReadiness);
        return endpoints;
    }

    private static async Task<IResult> CheckReadiness(
        PaymentsDbContext dbContext,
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
                title: "Payments database is unavailable.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        return Results.Problem(
            title: "Payments database is unavailable.",
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}
