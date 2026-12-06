FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /source
COPY src/CakeShop.Domain/CakeShop.Domain.csproj src/CakeShop.Domain/
COPY src/CakeShop.Application/CakeShop.Application.csproj src/CakeShop.Application/
COPY src/CakeShop.Infrastructure/CakeShop.Infrastructure.csproj src/CakeShop.Infrastructure/
COPY src/CakeShop.Api/CakeShop.Api.csproj src/CakeShop.Api/
RUN dotnet restore src/CakeShop.Api/CakeShop.Api.csproj
COPY src/ src/
RUN dotnet publish src/CakeShop.Api/CakeShop.Api.csproj --configuration Release --output /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "CakeShop.Api.dll"]
