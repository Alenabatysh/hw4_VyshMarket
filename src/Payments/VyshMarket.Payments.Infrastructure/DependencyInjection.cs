using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using VyshMarket.Messaging;
using VyshMarket.Payments.Application.Abstractions;
using VyshMarket.Payments.Infrastructure.Messaging;
using VyshMarket.Payments.Infrastructure.Persistence;
using VyshMarket.Payments.Infrastructure.Processing;

namespace VyshMarket.Payments.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddPaymentsInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("PaymentsDb")
            ?? throw new InvalidOperationException("ConnectionStrings:PaymentsDb is not configured.");
        services.AddDbContext<PaymentsDbContext>(options => options.UseNpgsql(connectionString));
        services.Configure<RabbitMqOptions>(configuration.GetSection("RabbitMq"));
        services.AddSingleton<RabbitMqClientFactory>();
        services.AddScoped<IPaymentsStore, PaymentsStore>();
        services.AddScoped<IPaymentMessageProcessor, PaymentMessageProcessor>();
        services.AddHostedService<PaymentsOutboxPublisherService>();
        services.AddHostedService<PaymentRequestConsumerService>();
        return services;
    }
}
