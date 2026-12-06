using CakeShop.Application.Catalog;
using CakeShop.Application.Common;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.Catalog;

public sealed class ProductOptionService(AppDbContext db)
{
    public async Task<IReadOnlyList<OptionGroupResponse>?> GetGroupsAsync(Guid productId, CancellationToken ct)
    {
        if (!await db.Products.AnyAsync(product => product.Id == productId, ct)) return null;
        return await db.OptionGroups.AsNoTracking().Where(group => group.ProductId == productId)
            .OrderBy(group => group.SortOrder).ThenBy(group => group.Name)
            .Select(group => ToGroupResponse(group)).ToListAsync(ct);
    }

    public async Task<Result<OptionGroupResponse>> CreateGroupAsync(Guid productId, OptionGroupRequest request, CancellationToken ct)
    {
        if (!await db.Products.AnyAsync(product => product.Id == productId, ct))
            return Result<OptionGroupResponse>.Failure("PRODUCT_NOT_FOUND", "Product not found.");
        if (await db.OptionGroups.AnyAsync(group => group.ProductId == productId && group.Name == request.Name.Trim(), ct))
            return Result<OptionGroupResponse>.Failure("OPTION_GROUP_EXISTS", "An option group with this name already exists for the product.");
        var group = new OptionGroup { ProductId = productId };
        Apply(group, request);
        db.OptionGroups.Add(group);
        Audit("product.option-group.created", group.Id);
        await db.SaveChangesAsync(ct);
        return Result<OptionGroupResponse>.Success(ToGroupResponse(group));
    }

    public async Task<Result<OptionGroupResponse>> UpdateGroupAsync(Guid productId, Guid groupId, OptionGroupRequest request, CancellationToken ct)
    {
        var group = await db.OptionGroups.SingleOrDefaultAsync(item => item.Id == groupId && item.ProductId == productId, ct);
        if (group is null) return Result<OptionGroupResponse>.Failure("OPTION_GROUP_NOT_FOUND", "Option group not found.");
        if (await db.OptionGroups.AnyAsync(item => item.Id != groupId && item.ProductId == productId && item.Name == request.Name.Trim(), ct))
            return Result<OptionGroupResponse>.Failure("OPTION_GROUP_EXISTS", "An option group with this name already exists for the product.");
        Apply(group, request);
        Audit("product.option-group.updated", groupId);
        await db.SaveChangesAsync(ct);
        return Result<OptionGroupResponse>.Success(ToGroupResponse(group));
    }

    public async Task<bool> DeleteGroupAsync(Guid productId, Guid groupId, CancellationToken ct)
    {
        var group = await db.OptionGroups.SingleOrDefaultAsync(item => item.Id == groupId && item.ProductId == productId, ct);
        if (group is null) return false;
        var values = await db.OptionValues.Where(value => value.OptionGroupId == groupId).ToListAsync(ct);
        var restrictions = await db.OptionValueBranches.Where(mapping => values.Select(value => value.Id).Contains(mapping.OptionValueId)).ToListAsync(ct);
        db.OptionValueBranches.RemoveRange(restrictions);
        db.OptionValues.RemoveRange(values);
        db.OptionGroups.Remove(group);
        Audit("product.option-group.deleted", groupId);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<Result<bool>> ReorderGroupsAsync(Guid productId, IReadOnlyList<Guid> groupIds, CancellationToken ct)
    {
        var ids = groupIds.Distinct().ToArray();
        if (ids.Length != groupIds.Count) return Result<bool>.Failure("DUPLICATE_OPTION_GROUP_IDS", "Option group ids must be unique.");
        var groups = await db.OptionGroups.Where(group => group.ProductId == productId && ids.Contains(group.Id)).ToListAsync(ct);
        if (groups.Count != ids.Length) return Result<bool>.Failure("OPTION_GROUP_NOT_FOUND", "One or more option groups were not found.");
        var byId = groups.ToDictionary(group => group.Id);
        for (var index = 0; index < ids.Length; index++) byId[ids[index]].SortOrder = index;
        Audit("product.option-groups.reordered", productId);
        await db.SaveChangesAsync(ct);
        return Result<bool>.Success(true);
    }

    public async Task<IReadOnlyList<OptionValueResponse>?> GetValuesAsync(Guid productId, Guid groupId, CancellationToken ct)
    {
        if (!await db.OptionGroups.AnyAsync(group => group.Id == groupId && group.ProductId == productId, ct)) return null;
        var values = await db.OptionValues.AsNoTracking().Where(value => value.OptionGroupId == groupId)
            .OrderBy(value => value.SortOrder).ThenBy(value => value.Label).ToListAsync(ct);
        return await ToValueResponsesAsync(values, ct);
    }

    public async Task<Result<OptionValueResponse>> CreateValueAsync(Guid productId, Guid groupId, OptionValueRequest request, CancellationToken ct)
    {
        var group = await db.OptionGroups.SingleOrDefaultAsync(item => item.Id == groupId && item.ProductId == productId, ct);
        if (group is null) return Result<OptionValueResponse>.Failure("OPTION_GROUP_NOT_FOUND", "Option group not found.");
        var validation = await ValidateValueAsync(group, request, ct);
        if (validation is not null) return Result<OptionValueResponse>.Failure(validation.Value.Code, validation.Value.Message);
        if (await db.OptionValues.AnyAsync(value => value.OptionGroupId == groupId && value.Label == request.Label.Trim(), ct))
            return Result<OptionValueResponse>.Failure("OPTION_VALUE_EXISTS", "An option value with this label already exists in the group.");
        var value = new OptionValue { OptionGroupId = groupId };
        Apply(value, request);
        if (value.IsDefault) await ClearDefaultAsync(groupId, null, ct);
        db.OptionValues.Add(value);
        AddBranchMappings(value.Id, request.AllowedBranchIds);
        Audit("product.option-value.created", value.Id);
        await db.SaveChangesAsync(ct);
        return Result<OptionValueResponse>.Success((await ToValueResponsesAsync([value], ct)).Single());
    }

    public async Task<Result<OptionValueResponse>> UpdateValueAsync(Guid productId, Guid groupId, Guid valueId,
        OptionValueRequest request, CancellationToken ct)
    {
        var group = await db.OptionGroups.SingleOrDefaultAsync(item => item.Id == groupId && item.ProductId == productId, ct);
        var value = await db.OptionValues.SingleOrDefaultAsync(item => item.Id == valueId && item.OptionGroupId == groupId, ct);
        if (group is null || value is null) return Result<OptionValueResponse>.Failure("OPTION_VALUE_NOT_FOUND", "Option value not found.");
        var validation = await ValidateValueAsync(group, request, ct);
        if (validation is not null) return Result<OptionValueResponse>.Failure(validation.Value.Code, validation.Value.Message);
        if (await db.OptionValues.AnyAsync(item => item.Id != valueId && item.OptionGroupId == groupId && item.Label == request.Label.Trim(), ct))
            return Result<OptionValueResponse>.Failure("OPTION_VALUE_EXISTS", "An option value with this label already exists in the group.");
        if (request.IsDefault) await ClearDefaultAsync(groupId, valueId, ct);
        Apply(value, request);
        await ReplaceBranchMappingsAsync(valueId, request.AllowedBranchIds, ct);
        Audit("product.option-value.updated", valueId);
        await db.SaveChangesAsync(ct);
        return Result<OptionValueResponse>.Success((await ToValueResponsesAsync([value], ct)).Single());
    }

    public async Task<bool> DeleteValueAsync(Guid productId, Guid groupId, Guid valueId, CancellationToken ct)
    {
        var value = await db.OptionValues.SingleOrDefaultAsync(item => item.Id == valueId && item.OptionGroupId == groupId &&
            db.OptionGroups.Any(group => group.Id == groupId && group.ProductId == productId), ct);
        if (value is null) return false;
        var restrictions = await db.OptionValueBranches.Where(mapping => mapping.OptionValueId == valueId).ToListAsync(ct);
        db.OptionValueBranches.RemoveRange(restrictions);
        db.OptionValues.Remove(value);
        Audit("product.option-value.deleted", valueId);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<Result<bool>> ReorderValuesAsync(Guid productId, Guid groupId, IReadOnlyList<Guid> valueIds, CancellationToken ct)
    {
        if (!await db.OptionGroups.AnyAsync(group => group.Id == groupId && group.ProductId == productId, ct))
            return Result<bool>.Failure("OPTION_GROUP_NOT_FOUND", "Option group not found.");
        var ids = valueIds.Distinct().ToArray();
        if (ids.Length != valueIds.Count) return Result<bool>.Failure("DUPLICATE_OPTION_VALUE_IDS", "Option value ids must be unique.");
        var values = await db.OptionValues.Where(value => value.OptionGroupId == groupId && ids.Contains(value.Id)).ToListAsync(ct);
        if (values.Count != ids.Length) return Result<bool>.Failure("OPTION_VALUE_NOT_FOUND", "One or more option values were not found.");
        var byId = values.ToDictionary(value => value.Id);
        for (var index = 0; index < ids.Length; index++) byId[ids[index]].SortOrder = index;
        Audit("product.option-values.reordered", groupId);
        await db.SaveChangesAsync(ct);
        return Result<bool>.Success(true);
    }

    private async Task<(string Code, string Message)?> ValidateValueAsync(OptionGroup group, OptionValueRequest request, CancellationToken ct)
    {
        if (group.Kind == OptionGroupKind.Colour && string.IsNullOrWhiteSpace(request.ColourHex) && string.IsNullOrWhiteSpace(request.SwatchImageUrl))
            return ("COLOUR_SWATCH_REQUIRED", "Colour values need a colour hex code or swatch image.");
        if (group.Kind != OptionGroupKind.Colour && (!string.IsNullOrWhiteSpace(request.ColourHex) || !string.IsNullOrWhiteSpace(request.SwatchImageUrl)))
            return ("COLOUR_FIELDS_NOT_ALLOWED", "Colour swatch fields can only be set on colour values.");
        var productId = group.ProductId;
        if (request.ProductImageId.HasValue && !await db.ProductImages.AnyAsync(image => image.Id == request.ProductImageId && image.ProductId == productId, ct))
            return ("PRODUCT_IMAGE_NOT_FOUND", "The mapped product image was not found for this product.");
        var branchIds = request.AllowedBranchIds.Distinct().ToArray();
        if (branchIds.Length != request.AllowedBranchIds.Count) return ("DUPLICATE_BRANCH_IDS", "Branch ids must be unique.");
        if (branchIds.Length > 0 && await db.Branches.CountAsync(branch => branchIds.Contains(branch.Id), ct) != branchIds.Length)
            return ("BRANCH_NOT_FOUND", "One or more branches were not found.");
        return null;
    }

    private async Task ClearDefaultAsync(Guid groupId, Guid? exceptId, CancellationToken ct)
    {
        var defaults = await db.OptionValues.Where(value => value.OptionGroupId == groupId && value.IsDefault && value.Id != exceptId).ToListAsync(ct);
        foreach (var item in defaults) item.IsDefault = false;
    }

    private void AddBranchMappings(Guid valueId, IEnumerable<Guid> branchIds)
    {
        foreach (var branchId in branchIds.Distinct()) db.OptionValueBranches.Add(new OptionValueBranch { OptionValueId = valueId, BranchId = branchId });
    }

    private async Task ReplaceBranchMappingsAsync(Guid valueId, IReadOnlyCollection<Guid> branchIds, CancellationToken ct)
    {
        var current = await db.OptionValueBranches.Where(mapping => mapping.OptionValueId == valueId).ToListAsync(ct);
        var desired = branchIds.ToHashSet();
        var existing = current.Select(mapping => mapping.BranchId).ToHashSet();
        db.OptionValueBranches.RemoveRange(current.Where(mapping => !desired.Contains(mapping.BranchId)));
        AddBranchMappings(valueId, desired.Where(branchId => !existing.Contains(branchId)));
    }

    private async Task<IReadOnlyList<OptionValueResponse>> ToValueResponsesAsync(IReadOnlyList<OptionValue> values, CancellationToken ct)
    {
        if (values.Count == 0) return [];
        var ids = values.Select(value => value.Id).ToArray();
        var branches = await db.OptionValueBranches.AsNoTracking().Where(mapping => ids.Contains(mapping.OptionValueId)).ToListAsync(ct);
        var branchLookup = branches.GroupBy(mapping => mapping.OptionValueId)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<Guid>)group.Select(mapping => mapping.BranchId).ToArray());
        return values.Select(value => ToValueResponse(value, branchLookup.GetValueOrDefault(value.Id, []))).ToArray();
    }

    private void Audit(string action, Guid id) => db.AuditLogs.Add(new AuditLog
    {
        TenantId = db.CurrentTenantId, Action = action, Entity = "Option", EntityId = id, At = DateTime.UtcNow
    });

    private static void Apply(OptionGroup group, OptionGroupRequest request)
    {
        group.Kind = request.Kind; group.Name = request.Name.Trim(); group.SelectionType = request.SelectionType;
        group.DisplayStyle = request.DisplayStyle; group.IsRequired = request.IsRequired; group.SortOrder = request.SortOrder; group.IsActive = request.IsActive;
    }

    private static void Apply(OptionValue value, OptionValueRequest request)
    {
        value.Label = request.Label.Trim(); value.ColourHex = request.ColourHex?.Trim().ToUpperInvariant();
        value.SwatchImageUrl = request.SwatchImageUrl?.Trim(); value.PriceDelta = request.PriceDelta; value.AbsolutePrice = request.AbsolutePrice;
        value.ProductionUnitsDelta = request.ProductionUnitsDelta; value.ProductImageId = request.ProductImageId;
        value.SortOrder = request.SortOrder; value.IsDefault = request.IsDefault; value.IsActive = request.IsActive;
    }

    private static OptionGroupResponse ToGroupResponse(OptionGroup group) => new(group.Id, group.ProductId, group.Kind, group.Name,
        group.SelectionType, group.DisplayStyle, group.IsRequired, group.SortOrder, group.IsActive);
    private static OptionValueResponse ToValueResponse(OptionValue value, IReadOnlyList<Guid> branchIds) => new(value.Id,
        value.OptionGroupId, value.Label, value.ColourHex, value.SwatchImageUrl, value.PriceDelta, value.AbsolutePrice,
        value.ProductionUnitsDelta, value.ProductImageId, value.SortOrder, value.IsDefault, value.IsActive, branchIds);
}
