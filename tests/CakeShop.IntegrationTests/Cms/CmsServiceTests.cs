using CakeShop.Application.Abstractions;
using CakeShop.Application.Cms;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Cms;
using CakeShop.Infrastructure.Persistence;
using CakeShop.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.IntegrationTests.Cms;

public sealed class CmsServiceTests
{
    [Fact]
    public async Task PublishedPageHonoursScheduleAndSanitizesRichText()
    {
        using var tenant = NewTenant(Guid.NewGuid());
        await using var db = CreateDb(tenant, $"cms-schedule-{Guid.NewGuid():N}");
        db.CmsPages.AddRange(
            new CmsPage { Title = "Available", Slug = "available", BodyHtml = "<p>Welcome</p><script>alert(1)</script><img src=x onerror=alert(1)><a href='javascript:alert(2)'>click</a>", IsPublished = true },
            new CmsPage { Title = "Scheduled", Slug = "scheduled", BodyHtml = "<p>Later</p>", IsPublished = true, PublishAtUtc = DateTime.UtcNow.AddHours(1) },
            new CmsPage { Title = "Expired", Slug = "expired", BodyHtml = "<p>Old</p>", IsPublished = true, UnpublishAtUtc = DateTime.UtcNow.AddHours(-1) },
            new CmsPage { Title = "Draft", Slug = "draft", BodyHtml = "<p>Draft</p>", IsPublished = false });
        await db.SaveChangesAsync();
        var service = Service(db);

        var page = await service.GetPublishedPageAsync("available", CancellationToken.None);
        Assert.NotNull(page);
        Assert.Contains("<p>Welcome</p>", page.BodyHtml, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<script", page.BodyHtml, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("onerror", page.BodyHtml, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("javascript:", page.BodyHtml, StringComparison.OrdinalIgnoreCase);
        Assert.Null(await service.GetPublishedPageAsync("scheduled", CancellationToken.None));
        Assert.Null(await service.GetPublishedPageAsync("expired", CancellationToken.None));
        Assert.Null(await service.GetPublishedPageAsync("draft", CancellationToken.None));
    }

    [Fact]
    public async Task CmsPublicContentIsIsolatedByTenantQueryFilters()
    {
        var tenantAId = Guid.NewGuid();
        var tenantBId = Guid.NewGuid();
        var database = $"cms-tenant-{Guid.NewGuid():N}";
        var tenantA = NewTenant(tenantAId);
        var tenantB = NewTenant(tenantBId);

        await using (var dbA = CreateDb(tenantA, database))
        {
            dbA.CmsPages.Add(new CmsPage { Title = "A page", Slug = "about", BodyHtml = "<p>A</p>", IsPublished = true });
            await dbA.SaveChangesAsync();
        }
        await using (var dbB = CreateDb(tenantB, database))
        {
            dbB.CmsPages.Add(new CmsPage { Title = "B page", Slug = "about", BodyHtml = "<p>B</p>", IsPublished = true });
            await dbB.SaveChangesAsync();
        }
        await using var readA = CreateDb(tenantA, database);
        await using var readB = CreateDb(tenantB, database);

        var pageA = await Service(readA).GetPublishedPageAsync("about", CancellationToken.None);
        var pageB = await Service(readB).GetPublishedPageAsync("about", CancellationToken.None);
        Assert.Equal("A page", pageA?.Title);
        Assert.Equal("B page", pageB?.Title);
        Assert.Single(await readA.CmsPages.ToListAsync());
        Assert.Single(await readB.CmsPages.ToListAsync());
    }

    [Fact]
    public async Task SavingRichContentStoresOnlySanitizedMarkup()
    {
        using var tenant = NewTenant(Guid.NewGuid());
        await using var db = CreateDb(tenant, $"cms-save-{Guid.NewGuid():N}");
        var service = Service(db);

        var page = await service.SavePageAsync(null, new CmsPageRequest(
            "Returns", "returns", null,
            "<h2>Returns</h2><script>steal()</script><p onclick='steal()'>Safe text</p>",
            true, null, null, "Returns", "Returns policy"), CancellationToken.None);

        Assert.NotNull(page);
        Assert.DoesNotContain("<script", page.BodyHtml, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("onclick", page.BodyHtml, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Safe text", page.BodyHtml);
        var persisted = await db.CmsPages.SingleAsync();
        Assert.Equal(page.BodyHtml, persisted.BodyHtml);
    }

    private static TenantContext NewTenant(Guid tenantId)
    {
        var tenant = new TenantContext();
        tenant.Set("cms.localhost", tenantId);
        return tenant;
    }

    private static AppDbContext CreateDb(TenantContext tenant, string database) => new(
        new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(database).Options,
        tenant, new TestCurrentUser());

    private static CmsService Service(AppDbContext db) => new(db, new TestFileStorage(), new RichTextSanitizer(), new HttpContextAccessor());

    private sealed class TestCurrentUser : ICurrentUser { public string? UserId => null; }

    private sealed class TestFileStorage : IFileStorage
    {
        public Task<StoredImageVariants> StoreImageAsync(Guid tenantId, string collection, Guid ownerId, Stream content, string originalFileName, CancellationToken cancellationToken) =>
            Task.FromResult(new StoredImageVariants($"{tenantId}/{collection}/{ownerId}", "/thumb.webp", "/medium.webp", "/large.webp"));
        public Task<StoredImageVariants> CopyImageAsync(Guid tenantId, string collection, Guid sourceOwnerId, Guid destinationOwnerId, string storageKey, CancellationToken cancellationToken) =>
            Task.FromResult(new StoredImageVariants(storageKey, "/thumb.webp", "/medium.webp", "/large.webp"));
        public Task DeleteImageAsync(Guid tenantId, string storageKey, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<StoredFile> StoreDocumentAsync(Guid tenantId, string collection, Guid ownerId, Stream content, string originalFileName, CancellationToken cancellationToken) =>
            Task.FromResult(new StoredFile($"{tenantId}/{collection}/{ownerId}", "/document", originalFileName, "application/octet-stream", 0));
    }
}
