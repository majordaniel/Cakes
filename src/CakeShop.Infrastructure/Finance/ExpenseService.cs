using System.Text.Json;
using CakeShop.Application.Abstractions;
using CakeShop.Application.Common;
using CakeShop.Application.Finance;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.BusinessSetup;
using CakeShop.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.Finance;

public sealed class ExpenseService(AppDbContext db, BranchScope scope, ICurrentUser currentUser,
    IFileStorage files, LedgerService ledger)
{
    private const string ApprovalLimitKey = "ExpenseApprovalLimit";

    public async Task<IReadOnlyList<ExpenseCategoryResponse>> ListCategoriesAsync(CancellationToken ct) =>
        await db.ExpenseCategories.AsNoTracking().OrderBy(x => x.Name)
            .Select(x => new ExpenseCategoryResponse(x.Id, x.Name, x.Code, x.Description, x.IsActive)).ToListAsync(ct);

    public async Task<Result<ExpenseCategoryResponse>> SaveCategoryAsync(Guid? id, ExpenseCategoryRequest request, CancellationToken ct)
    {
        var code = request.Code.Trim().ToLowerInvariant();
        if (await db.ExpenseCategories.AnyAsync(x => x.Code == code && (!id.HasValue || x.Id != id.Value), ct))
            return Result<ExpenseCategoryResponse>.Failure("CATEGORY_CODE_EXISTS", "An expense category with this code already exists.");
        var category = id.HasValue ? await db.ExpenseCategories.SingleOrDefaultAsync(x => x.Id == id.Value, ct) : null;
        if (id.HasValue && category is null) return Result<ExpenseCategoryResponse>.Failure("NOT_FOUND", "Expense category not found.");
        var created = category is null;
        category ??= new ExpenseCategory();
        category.Name = request.Name.Trim(); category.Code = code; category.Description = request.Description?.Trim(); category.IsActive = request.IsActive;
        if (created) db.ExpenseCategories.Add(category);
        Audit(created ? "expense-category.created" : "expense-category.updated", category.Id);
        await db.SaveChangesAsync(ct);
        return Result<ExpenseCategoryResponse>.Success(new(category.Id, category.Name, category.Code, category.Description, category.IsActive));
    }

    public async Task<PagedResult<ExpenseResponse>> ListAsync(Guid? branchId, Guid? categoryId, ExpenseStatus? status,
        DateOnly? from, DateOnly? to, int page, int pageSize, CancellationToken ct)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = scope.ForUserBranches(db.Expenses.AsNoTracking());
        if (branchId.HasValue) query = query.Where(x => x.BranchId == branchId.Value);
        if (categoryId.HasValue) query = query.Where(x => x.ExpenseCategoryId == categoryId.Value);
        if (status.HasValue) query = query.Where(x => x.Status == status.Value);
        if (from.HasValue) query = query.Where(x => x.ExpenseDate >= from.Value);
        if (to.HasValue) query = query.Where(x => x.ExpenseDate <= to.Value);
        var total = await query.LongCountAsync(ct);
        var rows = await query.OrderByDescending(x => x.ExpenseDate).ThenByDescending(x => x.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var categoryIds = rows.Select(x => x.ExpenseCategoryId).Distinct().ToArray();
        var categories = await db.ExpenseCategories.Where(x => categoryIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        return new(rows.Select(x => ToResponse(x, categories[x.ExpenseCategoryId])).ToArray(), page, pageSize, total);
    }

    public async Task<ExpenseResponse?> GetAsync(Guid id, CancellationToken ct)
    {
        var expense = await scope.ForUserBranches(db.Expenses.AsNoTracking()).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (expense is null) return null;
        var category = await db.ExpenseCategories.AsNoTracking().SingleAsync(x => x.Id == expense.ExpenseCategoryId, ct);
        return ToResponse(expense, category);
    }

    public async Task<Result<ExpenseResponse>> CreateAsync(ExpenseRequest request, CancellationToken ct)
    {
        if (!await scope.CanAccessAsync(request.BranchId, ct)) return Result<ExpenseResponse>.Failure("NOT_FOUND", "Branch not found.");
        var category = await db.ExpenseCategories.SingleOrDefaultAsync(x => x.Id == request.ExpenseCategoryId && x.IsActive, ct);
        if (category is null) return Result<ExpenseResponse>.Failure("CATEGORY_NOT_FOUND", "Active expense category not found.");
        var userId = Guid.TryParse(currentUser.UserId, out var parsedUserId) ? parsedUserId : (Guid?)null;
        var limit = (await GetApprovalLimitAsync(ct)).Amount;
        var expense = new Expense
        {
            BranchId = request.BranchId, ExpenseCategoryId = category.Id, Amount = request.Amount,
            ExpenseDate = request.ExpenseDate, Vendor = request.Vendor.Trim(), Description = request.Description?.Trim(),
            PaidFrom = request.PaidFrom, CreatedByUserId = userId,
            Status = request.Amount > limit ? ExpenseStatus.Pending : ExpenseStatus.Approved,
            ApprovedByUserId = null,
            ApprovedAtUtc = request.Amount > limit ? null : DateTime.UtcNow
        };
        db.Expenses.Add(expense);
        Audit("expense.created", expense.Id, new { expense.BranchId, expense.ExpenseCategoryId, expense.Amount, expense.Status });
        await db.SaveChangesAsync(ct);
        if (expense.Status == ExpenseStatus.Approved)
        {
            await ledger.PostExpenseAsync(expense, category, ct);
            Audit("expense.approved", expense.Id, new { automatic = true, expense.Amount });
            await db.SaveChangesAsync(ct);
        }
        return Result<ExpenseResponse>.Success(ToResponse(expense, category));
    }

    public async Task<Result<ExpenseResponse>> UploadReceiptAsync(Guid id, Stream content, string fileName, CancellationToken ct)
    {
        var expense = await scope.ForUserBranches(db.Expenses).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (expense is null) return Result<ExpenseResponse>.Failure("NOT_FOUND", "Expense not found.");
        if (expense.ReceiptStorageKey is not null) return Result<ExpenseResponse>.Failure("RECEIPT_ALREADY_UPLOADED", "A receipt is already attached to this expense.");
        var file = await files.StoreDocumentAsync(expense.TenantId, "expense-receipts", expense.Id, content, fileName, ct);
        expense.ReceiptStorageKey = file.StorageKey; expense.ReceiptUrl = file.Url; expense.ReceiptFileName = Path.GetFileName(fileName);
        Audit("expense.receipt-uploaded", expense.Id, new { expense.ReceiptFileName });
        await db.SaveChangesAsync(ct);
        var category = await db.ExpenseCategories.SingleAsync(x => x.Id == expense.ExpenseCategoryId, ct);
        return Result<ExpenseResponse>.Success(ToResponse(expense, category));
    }

    public async Task<Result<ExpenseResponse>> DecideAsync(Guid id, bool approve, string? note, CancellationToken ct)
    {
        var expense = await scope.ForUserBranches(db.Expenses).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (expense is null) return Result<ExpenseResponse>.Failure("NOT_FOUND", "Expense not found.");
        if (expense.Status != ExpenseStatus.Pending) return Result<ExpenseResponse>.Failure("NOT_PENDING", "Only pending expenses can be decided.");
        if (!Guid.TryParse(currentUser.UserId, out var userId)) return Result<ExpenseResponse>.Failure("UNAUTHENTICATED", "Staff identity is required.");
        if (expense.CreatedByUserId == userId) return Result<ExpenseResponse>.Failure("SELF_APPROVAL_BLOCKED", "You cannot approve or reject an expense you submitted.");
        expense.DecisionNote = note?.Trim();
        if (approve)
        {
            expense.Status = ExpenseStatus.Approved; expense.ApprovedByUserId = userId; expense.ApprovedAtUtc = DateTime.UtcNow;
        }
        else
        {
            expense.Status = ExpenseStatus.Rejected; expense.RejectedByUserId = userId; expense.RejectedAtUtc = DateTime.UtcNow;
        }
        Audit(approve ? "expense.approved" : "expense.rejected", expense.Id, new { expense.Amount, expense.DecisionNote });
        if (approve)
        {
            var category = await db.ExpenseCategories.SingleAsync(x => x.Id == expense.ExpenseCategoryId, ct);
            await ledger.PostExpenseAsync(expense, category, ct);
        }
        await db.SaveChangesAsync(ct);
        var savedCategory = await db.ExpenseCategories.SingleAsync(x => x.Id == expense.ExpenseCategoryId, ct);
        return Result<ExpenseResponse>.Success(ToResponse(expense, savedCategory));
    }

    public async Task<ExpenseApprovalLimitResponse> GetApprovalLimitAsync(CancellationToken ct) =>
        new(await GetLimitAsync(ApprovalLimitKey, 100_000m, ct));

    public async Task<ExpenseApprovalLimitResponse> SetApprovalLimitAsync(decimal amount, CancellationToken ct)
    {
        await SetLimitAsync(ApprovalLimitKey, amount, ct);
        Audit("expense.approval-limit.updated", Guid.Empty, new { amount });
        await db.SaveChangesAsync(ct);
        return new(amount);
    }

    private async Task<decimal> GetLimitAsync(string key, decimal fallback, CancellationToken ct)
    {
        var value = await db.TenantSettings.Where(x => x.Key == key).Select(x => x.Value).SingleOrDefaultAsync(ct);
        return decimal.TryParse(value, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var amount) && amount >= 0 ? amount : fallback;
    }

    private async Task SetLimitAsync(string key, decimal amount, CancellationToken ct)
    {
        var setting = await db.TenantSettings.SingleOrDefaultAsync(x => x.Key == key, ct);
        var value = amount.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (setting is null) db.TenantSettings.Add(new TenantSetting { Key = key, Value = value });
        else setting.Value = value;
    }

    private void Audit(string action, Guid id, object? data = null) => db.AuditLogs.Add(new AuditLog
    { TenantId = db.CurrentTenantId, UserId = Guid.TryParse(currentUser.UserId, out var userId) ? userId : null,
        Action = action, Entity = "Expense", EntityId = id, At = DateTime.UtcNow,
        AfterJson = data is null ? null : JsonSerializer.Serialize(data) });

    private static ExpenseResponse ToResponse(Expense x, ExpenseCategory category) => new(x.Id, x.BranchId,
        x.ExpenseCategoryId, category.Name, x.Amount, x.ExpenseDate, x.Vendor, x.Description, x.PaidFrom,
        x.ReceiptUrl, x.ReceiptFileName, x.Status, x.CreatedByUserId, x.ApprovedByUserId, x.RejectedByUserId,
        x.ApprovedAtUtc, x.RejectedAtUtc, x.DecisionNote);
}
