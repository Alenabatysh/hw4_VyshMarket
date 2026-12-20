var builder = WebApplication.CreateBuilder(args);
builder.Services.AddReverseProxy().LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));
var app = builder.Build();
app.MapGet("/", () => Results.Ok(new
{
    service = "VyshMarket API Gateway",
    orders = "/api/orders",
    payments = "/api/payments",
    health = "/health"
}));
app.MapGet("/health", () => Results.Ok(new { status = "Healthy", service = "API Gateway" }));
app.MapReverseProxy();
app.Run();
