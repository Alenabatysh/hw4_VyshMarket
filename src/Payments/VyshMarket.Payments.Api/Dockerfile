FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY . .
RUN dotnet restore src/Payments/VyshMarket.Payments.Api/VyshMarket.Payments.Api.csproj
RUN dotnet publish src/Payments/VyshMarket.Payments.Api/VyshMarket.Payments.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "VyshMarket.Payments.Api.dll"]
