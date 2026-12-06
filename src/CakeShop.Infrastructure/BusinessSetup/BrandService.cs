using CakeShop.Application.BusinessSetup;
using CakeShop.Application.Common;
using CakeShop.Domain.Entities;
using CakeShop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.BusinessSetup;

public sealed class BrandService(AppDbContext db)
{
    public async Task<PagedResult<BrandResponse>> GetBrandsAsync(PageQuery page, CancellationToken ct)
    {
        var query = db.Brands.AsNoTracking().OrderBy(brand => brand.Name);
        var total = await query.LongCountAsync(ct);
        var items = await query.Skip((page.SafePage - 1) * page.SafePageSize).Take(page.SafePageSize)
            .Select(brand => ToResponse(brand)).ToListAsync(ct);
        return new(items, page.SafePage, page.SafePageSize, total);
    }

    public async Task<Result<BrandResponse>> CreateBrandAsync(BrandRequest request, CancellationToken ct)
    {
        var slug = request.Slug.Trim().ToLowerInvariant();
        if (await db.Brands.AnyAsync(brand => brand.Slug == slug, ct))
            return Result<BrandResponse>.Failure("BRAND_SLUG_EXISTS", "A brand with this slug already exists.");
        if (request.ParentBrandId.HasValue && !await db.Brands.AnyAsync(brand => brand.Id == request.ParentBrandId, ct))
            return Result<BrandResponse>.Failure("PARENT_BRAND_NOT_FOUND", "Parent brand not found.");
        var brand = new Brand(); Apply(brand, request, slug); db.Brands.Add(brand);
        Audit("brand.created", brand.Id); await db.SaveChangesAsync(ct);
        return Result<BrandResponse>.Success(ToResponse(brand));
    }

    public async Task<Result<BrandResponse>> UpdateBrandAsync(Guid id, BrandRequest request, CancellationToken ct)
    {
        var brand = await db.Brands.SingleOrDefaultAsync(item => item.Id == id, ct);
        if (brand is null) return Result<BrandResponse>.Failure("NOT_FOUND", "Brand not found.");
        var slug = request.Slug.Trim().ToLowerInvariant();
        if (await db.Brands.AnyAsync(item => item.Id != id && item.Slug == slug, ct))
            return Result<BrandResponse>.Failure("BRAND_SLUG_EXISTS", "A brand with this slug already exists.");
        if (request.ParentBrandId == id || (request.ParentBrandId.HasValue && !await db.Brands.AnyAsync(item => item.Id == request.ParentBrandId, ct)))
            return Result<BrandResponse>.Failure("INVALID_PARENT_BRAND", "Parent brand is invalid.");
        Apply(brand, request, slug); Audit("brand.updated", id); await db.SaveChangesAsync(ct);
        return Result<BrandResponse>.Success(ToResponse(brand));
    }

    public async Task<bool> DeleteBrandAsync(Guid id, CancellationToken ct)
    {
        var brand = await db.Brands.SingleOrDefaultAsync(item => item.Id == id, ct);
        if (brand is null || await db.Brands.AnyAsync(item => item.ParentBrandId == id, ct)) return false;
        db.Brands.Remove(brand); Audit("brand.deleted", id); await db.SaveChangesAsync(ct); return true;
    }

    private void Audit(string action, Guid id) => db.AuditLogs.Add(new AuditLog { TenantId = db.CurrentTenantId, Action = action, Entity = "Brand", EntityId = id, At = DateTime.UtcNow });
    private static void Apply(Brand brand, BrandRequest request, string slug)
    { brand.ParentBrandId = request.ParentBrandId; brand.Name = request.Name.Trim(); brand.Slug = slug; brand.Description = request.Description?.Trim(); brand.LogoUrl = request.LogoUrl?.Trim(); brand.IsActive = request.IsActive; }
    private static BrandResponse ToResponse(Brand brand) => new(brand.Id, brand.ParentBrandId, brand.Name, brand.Slug, brand.Description, brand.LogoUrl, brand.IsActive);
}
