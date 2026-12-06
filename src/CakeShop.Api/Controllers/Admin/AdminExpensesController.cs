using CakeShop.Api.Authorization;
using CakeShop.Application.Finance;
using CakeShop.Domain.Enums;
using CakeShop.Infrastructure.Finance;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin/expenses")]
[HasAnyPermission("expenses.view", "finance.view", "finance.view-branch")]
public sealed class AdminExpensesController(ExpenseService expenses) : ControllerBase
{
    [HttpGet("categories")]
    public Task<IReadOnlyList<ExpenseCategoryResponse>> Categories(CancellationToken ct) => expenses.ListCategoriesAsync(ct);

    [HttpPost("categories")]
    [HasPermission("expenses.manage")]
    public async Task<IActionResult> CreateCategory(ExpenseCategoryRequest request, CancellationToken ct)
    {
        var result = await expenses.SaveCategoryAsync(null, request, ct);
        return result.IsSuccess ? CreatedAtAction(nameof(Categories), result.Value) : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage });
    }

    [HttpPut("categories/{id:guid}")]
    [HasPermission("expenses.manage")]
    public async Task<IActionResult> UpdateCategory(Guid id, ExpenseCategoryRequest request, CancellationToken ct)
    {
        var result = await expenses.SaveCategoryAsync(id, request, ct);
        return result.IsSuccess ? Ok(result.Value) : result.ErrorCode == "NOT_FOUND" ? NotFound() : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage });
    }

    [HttpGet("approval-limit")]
    [HasPermission("expenses.manage")]
    public Task<ExpenseApprovalLimitResponse> ApprovalLimit(CancellationToken ct) => expenses.GetApprovalLimitAsync(ct);

    [HttpPut("approval-limit")]
    [HasPermission("expenses.manage")]
    public Task<ExpenseApprovalLimitResponse> SetApprovalLimit(ExpenseApprovalLimitRequest request, CancellationToken ct) =>
        expenses.SetApprovalLimitAsync(request.Amount, ct);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] Guid? branchId, [FromQuery] Guid? categoryId,
        [FromQuery] string? status, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default)
    {
        ExpenseStatus? parsed = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse(status, true, out ExpenseStatus value)) return BadRequest(new { code = "INVALID_STATUS" });
            parsed = value;
        }
        return Ok(await expenses.ListAsync(branchId, categoryId, parsed, from, to, page, pageSize, ct));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var item = await expenses.GetAsync(id, ct);
        return item is null ? NotFound() : Ok(item);
    }

    [HttpPost]
    [HasPermission("expenses.manage")]
    public async Task<IActionResult> Create(ExpenseRequest request, CancellationToken ct)
    {
        var result = await expenses.CreateAsync(request, ct);
        if (result.IsSuccess) return CreatedAtAction(nameof(Get), new { id = result.Value!.Id }, result.Value);
        return result.ErrorCode == "NOT_FOUND" ? NotFound() : result.ErrorCode == "CATEGORY_NOT_FOUND"
            ? BadRequest(new { code = result.ErrorCode, message = result.ErrorMessage })
            : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage });
    }

    [HttpPost("{id:guid}/receipt")]
    [HasPermission("expenses.manage")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<IActionResult> UploadReceipt(Guid id, IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0) return BadRequest(new { code = "RECEIPT_REQUIRED" });
        await using var stream = file.OpenReadStream();
        var result = await expenses.UploadReceiptAsync(id, stream, file.FileName, ct);
        return result.IsSuccess ? Ok(result.Value) : result.ErrorCode == "NOT_FOUND" ? NotFound() : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage });
    }

    [HttpPost("{id:guid}/approve")]
    [HasPermission("expenses.approve")]
    public Task<IActionResult> Approve(Guid id, ExpenseDecisionRequest request, CancellationToken ct) => Decide(id, true, request.Note, ct);

    [HttpPost("{id:guid}/reject")]
    [HasPermission("expenses.approve")]
    public Task<IActionResult> Reject(Guid id, ExpenseDecisionRequest request, CancellationToken ct) => Decide(id, false, request.Note, ct);

    private async Task<IActionResult> Decide(Guid id, bool approve, string? note, CancellationToken ct)
    {
        var result = await expenses.DecideAsync(id, approve, note, ct);
        return result.IsSuccess ? Ok(result.Value) : result.ErrorCode == "NOT_FOUND" ? NotFound() : Conflict(new { code = result.ErrorCode, message = result.ErrorMessage });
    }
}
