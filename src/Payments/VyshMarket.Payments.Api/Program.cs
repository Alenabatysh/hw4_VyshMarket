using VyshMarket.Payments.Api.Endpoints;
using VyshMarket.Payments.Api.Extensions;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddPaymentsApi(builder.Configuration);

var app = builder.Build();

await app.InitializePaymentsDatabaseAsync();
app.UseSwagger();
app.UseSwaggerUI();
app.MapPaymentsEndpoints();
app.MapPaymentsHealthEndpoints();
app.MapGet("/", () => Results.Ok(new { service = "Payments Service", docs = "/swagger" }));

app.Run();
