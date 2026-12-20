using VyshMarket.Orders.Api.Endpoints;
using VyshMarket.Orders.Api.Extensions;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddOrdersApi(builder.Configuration);

var app = builder.Build();

await app.InitializeOrdersDatabaseAsync();
app.UseSwagger();
app.UseSwaggerUI();
app.MapOrdersEndpoints();
app.MapOrdersHealthEndpoints();
app.MapGet("/", () => Results.Ok(new { service = "Orders Service", docs = "/swagger" }));

app.Run();
