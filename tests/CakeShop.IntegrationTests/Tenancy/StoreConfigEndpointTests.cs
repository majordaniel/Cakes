using System.Net;
using System.Text.Json;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CakeShop.IntegrationTests.Tenancy;

public sealed class StoreConfigEndpointTests
{
    [Fact]
    public async Task StoreConfigRouteReturnsOnlyTheTenantForTheRequestHost()
    {
        var databaseName = $"store-config-http-{Guid.NewGuid():N}";
        using var factory = new TenantApiFactory(databaseName);
        using var client = factory.CreateClient();
        var (tenantA, tenantB) = await factory.SeedAsync();

        using var requestA = new HttpRequestMessage(HttpMethod.Get, "/api/v1/store/config")
        {
            Headers = { Host = "cakesandcream.local" }
        };
        var responseA = await client.SendAsync(requestA);
        Assert.Equal(HttpStatusCode.OK, responseA.StatusCode);
        using var payloadA = JsonDocument.Parse(await responseA.Content.ReadAsStringAsync());
        Assert.Equal(tenantA.Id.ToString(), payloadA.RootElement.GetProperty("tenantId").GetString());
        Assert.Equal("Cakes & Cream", payloadA.RootElement.GetProperty("tenantName").GetString());
        Assert.Equal("#8B2942", payloadA.RootElement.GetProperty("theme").GetProperty("primaryColor").GetString());
        Assert.DoesNotContain("Sugar Bloom", payloadA.RootElement.GetRawText());

        using var guessedRequest = new HttpRequestMessage(HttpMethod.Get,
            $"/api/v1/store/config?tenantId={tenantB.Id}")
        {
            Headers = { Host = "cakesandcream.local" }
        };
        var guessedResponse = await client.SendAsync(guessedRequest);
        Assert.Equal(HttpStatusCode.OK, guessedResponse.StatusCode);
        using var guessedPayload = JsonDocument.Parse(await guessedResponse.Content.ReadAsStringAsync());
        Assert.Equal(tenantA.Id.ToString(), guessedPayload.RootElement.GetProperty("tenantId").GetString());

        using var requestB = new HttpRequestMessage(HttpMethod.Get, "/api/v1/store/config")
        {
            Headers = { Host = "sugarbloom.local" }
        };
        var responseB = await client.SendAsync(requestB);
        Assert.Equal(HttpStatusCode.OK, responseB.StatusCode);
        using var payloadB = JsonDocument.Parse(await responseB.Content.ReadAsStringAsync());
        Assert.Equal(tenantB.Id.ToString(), payloadB.RootElement.GetProperty("tenantId").GetString());
        Assert.Equal("Sugar Bloom", payloadB.RootElement.GetProperty("tenantName").GetString());
        Assert.DoesNotContain("Cakes & Cream", payloadB.RootElement.GetRawText());
    }

    [Fact]
    public async Task UnknownHostDoesNotReceiveTenantConfiguration()
    {
        using var factory = new TenantApiFactory($"store-config-unknown-{Guid.NewGuid():N}");
        using var client = factory.CreateClient();
        await factory.SeedAsync();

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/store/config")
        {
            Headers = { Host = "unknown.local" }
        };
        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task StorefrontOutputCacheDoesNotShareCatalogResponsesAcrossTenantHosts()
    {
        using var factory = new TenantApiFactory($"store-catalog-cache-{Guid.NewGuid():N}");
        using var client = factory.CreateClient();
        await factory.SeedAsync();

        async Task<string> ProductNameFor(string host)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/store/products/shared-cake")
            {
                Headers = { Host = host }
            };
            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return json.RootElement.GetProperty("name").GetString()!;
        }

        Assert.Equal("Cakes & Cream Shared Cake", await ProductNameFor("cakesandcream.local"));
        Assert.Equal("Sugar Bloom Shared Cake", await ProductNameFor("sugarbloom.local"));
    }

    private sealed class TenantApiFactory(string databaseName) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = string.Empty,
                    ["Tenancy:InternalApiKey"] = "integration-test-internal-key"
                }));
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<AppDbContext>();
                services.RemoveAll<DbContextOptions<AppDbContext>>();
                services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(databaseName));
            });
        }

        public async Task<(Tenant TenantA, Tenant TenantB)> SeedAsync()
        {
            await using var scope = Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var tenantContext = scope.ServiceProvider.GetRequiredService<TenantContext>();
            var tenantA = new Tenant { Name = "Cakes & Cream", Slug = "http-cakes-cream" };
            var tenantB = new Tenant { Name = "Sugar Bloom", Slug = "http-sugar-bloom" };
            db.Tenants.AddRange(tenantA, tenantB);
            await db.SaveChangesAsync();

            tenantContext.Set("cakesandcream.local", tenantA.Id);
            db.Products.Add(new Product { Name = "Cakes & Cream Shared Cake", Slug = "shared-cake", BasePrice = 12000m });
            db.TenantDomains.Add(new TenantDomain { Host = "cakesandcream.local", IsPrimary = true, IsVerified = true });
            db.TenantThemes.Add(new TenantTheme { PrimaryColor = "#8B2942", SecondaryColor = "#F7E8E5" });
            db.TenantSettings.Add(new TenantSetting { Key = "StorefrontName", Value = "Cakes & Cream" });
            await db.SaveChangesAsync();

            tenantContext.Set("sugarbloom.local", tenantB.Id);
            db.Products.Add(new Product { Name = "Sugar Bloom Shared Cake", Slug = "shared-cake", BasePrice = 15000m });
            db.TenantDomains.Add(new TenantDomain { Host = "sugarbloom.local", IsPrimary = true, IsVerified = true });
            db.TenantThemes.Add(new TenantTheme { PrimaryColor = "#6A4C93", SecondaryColor = "#EFE8F7" });
            db.TenantSettings.Add(new TenantSetting { Key = "StorefrontName", Value = "Sugar Bloom" });
            await db.SaveChangesAsync();
            tenantContext.Set(null, null);
            return (tenantA, tenantB);
        }
    }
}
