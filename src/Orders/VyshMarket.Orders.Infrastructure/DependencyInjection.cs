using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using VyshMarket.Messaging;
using VyshMarket.Orders.Application.Abstractions;
using VyshMarket.Orders.Infrastructure.Messaging;
using VyshMarket.Orders.Infrastructure.Persistence;
using VyshMarket.Orders.Infrastructure.Processing;

namespace VyshMarket.Orders.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddOrdersInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("OrdersDb")
            ?? throw new InvalidOperationException("ConnectionStrings:OrdersDb is not configured.");
        services.AddDbContext<OrdersDbContext>(options => options.UseNpgsql(connectionString));
        services.Configure<RabbitMqOptions>(configuration.GetSection("RabbitMq"));
        services.AddSingleton<RabbitMqClientFactory>();
        services.AddScoped<IOrdersRepository, OrdersRepository>();
        services.AddScoped<IOrderPaymentResultProcessor, OrderPaymentResultProcessor>();
        services.AddHostedService<OrdersOutboxPublisherService>();
        services.AddHostedService<PaymentResultConsumerService>();
        return services;
    }
}
