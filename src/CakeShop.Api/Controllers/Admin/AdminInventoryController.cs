using CakeShop.Api.Authorization;
using CakeShop.Application.Inventory;
using CakeShop.Infrastructure.Inventory;
using Microsoft.AspNetCore.Mvc;

namespace CakeShop.Api.Controllers.Admin;

[ApiController]
[Route("api/v1/admin/inventory")]
public sealed class AdminInventoryController(InventoryService inventory) : ControllerBase
{
    [HttpGet("suppliers")][HasAnyPermission("inventory.view", "inventory.manage")]
    public async Task<IActionResult> Suppliers(CancellationToken ct) { var r = await inventory.SuppliersAsync(ct); return r is null ? Forbid() : Ok(r); }
    [HttpPost("suppliers")][HasPermission("inventory.manage")]
    public async Task<IActionResult> CreateSupplier(SupplierRequest request, CancellationToken ct) { var r = await inventory.SaveSupplierAsync(null, request, ct); return r is null ? BadRequest() : StatusCode(StatusCodes.Status201Created, r); }
    [HttpPut("suppliers/{id:guid}")][HasPermission("inventory.manage")]
    public async Task<IActionResult> UpdateSupplier(Guid id, SupplierRequest request, CancellationToken ct) { var r = await inventory.SaveSupplierAsync(id, request, ct); return r is null ? NotFound() : Ok(r); }
    [HttpPut("suppliers/{id:guid}/active")][HasPermission("inventory.manage")]
    public async Task<IActionResult> SetSupplierActive(Guid id, SetInventoryActiveRequest request, CancellationToken ct) => await inventory.SetSupplierActiveAsync(id, request.IsActive, ct) ? NoContent() : NotFound();

    [HttpGet("ingredients")][HasAnyPermission("inventory.view", "inventory.manage")]
    public async Task<IActionResult> Ingredients(CancellationToken ct) { var r = await inventory.IngredientsAsync(ct); return r is null ? Forbid() : Ok(r); }
    [HttpPost("ingredients")][HasPermission("inventory.manage")]
    public async Task<IActionResult> CreateIngredient(IngredientRequest request, CancellationToken ct) { var r = await inventory.SaveIngredientAsync(null, request, ct); return r is null ? BadRequest() : StatusCode(StatusCodes.Status201Created, r); }
    [HttpPut("ingredients/{id:guid}")][HasPermission("inventory.manage")]
    public async Task<IActionResult> UpdateIngredient(Guid id, IngredientRequest request, CancellationToken ct) { var r = await inventory.SaveIngredientAsync(id, request, ct); return r is null ? NotFound() : Ok(r); }
    [HttpPut("ingredients/{id:guid}/active")][HasPermission("inventory.manage")]
    public async Task<IActionResult> SetIngredientActive(Guid id, SetInventoryActiveRequest request, CancellationToken ct) => await inventory.SetIngredientActiveAsync(id, request.IsActive, ct) ? NoContent() : NotFound();

    [HttpGet("stock")][HasAnyPermission("inventory.view", "inventory.manage")]
    public async Task<IActionResult> Stock([FromQuery] Guid? branchId, CancellationToken ct) { var r = await inventory.StockAsync(branchId, ct); return r is null ? Forbid() : Ok(r); }
    [HttpPost("stock/adjustments")][HasPermission("inventory.manage")]
    public async Task<IActionResult> Adjust(StockAdjustmentRequest request, CancellationToken ct) { var r = await inventory.AdjustStockAsync(request, ct); return r is null ? BadRequest(new { code = "INVALID_OR_FORBIDDEN_ADJUSTMENT" }) : Ok(r); }
    [HttpGet("stock/low")][HasAnyPermission("inventory.view", "inventory.manage")]
    public async Task<IActionResult> LowStock([FromQuery] Guid? branchId, CancellationToken ct) { var r = await inventory.LowStockAsync(branchId, ct); return r is null ? Forbid() : Ok(r); }
    [HttpGet("movements")][HasAnyPermission("inventory.view", "inventory.manage")]
    public async Task<IActionResult> Movements([FromQuery] Guid? branchId, [FromQuery] Guid? ingredientId, CancellationToken ct) { var r = await inventory.MovementsAsync(branchId, ingredientId, ct); return r is null ? Forbid() : Ok(r); }

    [HttpGet("purchase-orders")][HasAnyPermission("inventory.view", "inventory.manage")]
    public async Task<IActionResult> PurchaseOrders([FromQuery] Guid? branchId, CancellationToken ct) { var r = await inventory.ListPurchaseOrdersAsync(branchId, ct); return r is null ? Forbid() : Ok(r); }
    [HttpPost("purchase-orders")][HasPermission("inventory.manage")]
    public async Task<IActionResult> CreatePurchaseOrder(PurchaseOrderRequest request, CancellationToken ct) { var r = await inventory.CreatePurchaseOrderAsync(request, ct); return r is null ? BadRequest() : Ok(r); }
    [HttpPost("purchase-orders/{id:guid}/receive")][HasPermission("inventory.manage")]
    public async Task<IActionResult> ReceivePurchaseOrder(Guid id, ReceivePurchaseOrderRequest request, CancellationToken ct) { var r = await inventory.ReceivePurchaseOrderAsync(id, request, ct); return r is null ? BadRequest() : Ok(r); }
    [HttpGet("transfers")][HasAnyPermission("inventory.view", "inventory.manage")]
    public async Task<IActionResult> Transfers([FromQuery] Guid? branchId, CancellationToken ct) { var r = await inventory.ListTransfersAsync(branchId, ct); return r is null ? Forbid() : Ok(r); }
    [HttpPost("transfers")][HasPermission("inventory.manage")]
    public async Task<IActionResult> CreateTransfer(StockTransferRequest request, CancellationToken ct) { var r = await inventory.CreateTransferAsync(request, ct); return r is null ? BadRequest() : Ok(r); }
    [HttpPost("transfers/{id:guid}/send")][HasPermission("inventory.manage")]
    public async Task<IActionResult> SendTransfer(Guid id, CancellationToken ct) { var r = await inventory.SendTransferAsync(id, ct); return r is null ? BadRequest() : Ok(r); }
    [HttpPost("transfers/{id:guid}/receive")][HasPermission("inventory.manage")]
    public async Task<IActionResult> ReceiveTransfer(Guid id, ReceiveStockTransferRequest request, CancellationToken ct) { var r = await inventory.ReceiveTransferAsync(id, request, ct); return r is null ? BadRequest() : Ok(r); }
    [HttpPost("wastage")][HasPermission("inventory.manage")]
    public async Task<IActionResult> Wastage(WastageRequest request, CancellationToken ct) { var r = await inventory.RecordWastageAsync(request, ct); return r is null ? BadRequest() : Ok(r); }
    [HttpGet("wastage")][HasAnyPermission("inventory.view", "inventory.manage")]
    public async Task<IActionResult> WastageList([FromQuery] Guid? branchId, CancellationToken ct) { var r = await inventory.WastageAsync(branchId, ct); return r is null ? Forbid() : Ok(r); }
    [HttpPost("counts")][HasPermission("inventory.manage")]
    public async Task<IActionResult> CreateCount(StockCountRequest request, CancellationToken ct) { var r = await inventory.CreateStockCountAsync(request, ct); return r is null ? BadRequest() : Ok(r); }
    [HttpGet("counts")][HasAnyPermission("inventory.view", "inventory.manage")]
    public async Task<IActionResult> Counts([FromQuery] Guid? branchId, CancellationToken ct) { var r = await inventory.StockCountsAsync(branchId, ct); return r is null ? Forbid() : Ok(r); }
    [HttpPost("counts/{id:guid}/approve")][HasPermission("inventory.manage")]
    public async Task<IActionResult> ApproveCount(Guid id, CancellationToken ct) { var r = await inventory.ApproveStockCountAsync(id, ct); return r is null ? BadRequest() : Ok(r); }
    [HttpGet("recipes")][HasAnyPermission("inventory.view", "inventory.manage")]
    public async Task<IActionResult> Recipes(CancellationToken ct) { var r = await inventory.RecipesAsync(ct); return r is null ? Forbid() : Ok(r); }
    [HttpPost("recipes")][HasPermission("inventory.manage")]
    public async Task<IActionResult> CreateRecipe(RecipeRequest request, CancellationToken ct) { var r = await inventory.SaveRecipeAsync(null, request, ct); return r is null ? BadRequest() : Ok(r); }
    [HttpPut("recipes/{id:guid}")][HasPermission("inventory.manage")]
    public async Task<IActionResult> UpdateRecipe(Guid id, RecipeRequest request, CancellationToken ct) { var r = await inventory.SaveRecipeAsync(id, request, ct); return r is null ? NotFound() : Ok(r); }
    [HttpGet("product-costs")][HasAnyPermission("inventory.view", "inventory.manage")]
    public async Task<IActionResult> ProductCosts(CancellationToken ct) { var r = await inventory.ProductCostsAsync(ct); return r is null ? Forbid() : Ok(r); }
}
