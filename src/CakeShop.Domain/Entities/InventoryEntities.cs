using CakeShop.Domain.Common;

namespace CakeShop.Domain.Entities;

public sealed class Supplier : TenantEntity
{
    public string Name { get; set; } = string.Empty;
    public string? ContactName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class Ingredient : TenantEntity
{
    public string Name { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public decimal ReorderLevel { get; set; }
    public decimal CostPerUnit { get; set; }
    public string Currency { get; set; } = "NGN";
    public bool IsActive { get; set; } = true;
}

public sealed class IngredientStock : TenantEntity, IBranchScoped
{
    public Guid BranchId { get; set; }
    public Guid IngredientId { get; set; }
    public decimal Quantity { get; set; }
    public byte[] RowVersion { get; set; } = [];
}

public sealed class StockMovement : TenantEntity, IBranchScoped
{
    public Guid BranchId { get; set; }
    public Guid IngredientId { get; set; }
    public string Type { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public string Reference { get; set; } = string.Empty;
    public string? Note { get; set; }
    public Guid? SourceId { get; set; }
    public DateTime MovedAtUtc { get; set; } = DateTime.UtcNow;
    public Guid? CreatedByUserId { get; set; }
}

public sealed class PurchaseOrder : TenantEntity, IBranchScoped
{
    public Guid BranchId { get; set; }
    public Guid SupplierId { get; set; }
    public string Number { get; set; } = string.Empty;
    public string Status { get; set; } = "Open";
    public DateOnly OrderedDate { get; set; }
    public DateOnly? ExpectedDate { get; set; }
    public DateOnly? ReceivedDate { get; set; }
    public string? Note { get; set; }
}

public sealed class PurchaseOrderLine : TenantEntity
{
    public Guid PurchaseOrderId { get; set; }
    public Guid IngredientId { get; set; }
    public decimal QuantityOrdered { get; set; }
    public decimal QuantityReceived { get; set; }
    public decimal UnitCost { get; set; }
}

public sealed class StockTransfer : TenantEntity
{
    public Guid FromBranchId { get; set; }
    public Guid ToBranchId { get; set; }
    public string Status { get; set; } = "Draft";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? SentAtUtc { get; set; }
    public DateTime? ReceivedAtUtc { get; set; }
    public Guid? SentByUserId { get; set; }
    public Guid? ReceivedByUserId { get; set; }
    public string? DiscrepancyNote { get; set; }
}

public sealed class StockTransferLine : TenantEntity
{
    public Guid StockTransferId { get; set; }
    public Guid IngredientId { get; set; }
    public decimal QuantitySent { get; set; }
    public decimal? QuantityReceived { get; set; }
}

public sealed class WastageRecord : TenantEntity, IBranchScoped
{
    public Guid BranchId { get; set; }
    public Guid IngredientId { get; set; }
    public decimal Quantity { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateOnly WastedOn { get; set; }
    public Guid? RecordedByUserId { get; set; }
}

public sealed class StockCount : TenantEntity, IBranchScoped
{
    public Guid BranchId { get; set; }
    public DateOnly CountDate { get; set; }
    public string Status { get; set; } = "PendingApproval";
    public Guid? CountedByUserId { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public string? Note { get; set; }
}

public sealed class StockCountLine : TenantEntity
{
    public Guid StockCountId { get; set; }
    public Guid IngredientId { get; set; }
    public decimal ExpectedQuantity { get; set; }
    public decimal CountedQuantity { get; set; }
    public decimal Variance => CountedQuantity - ExpectedQuantity;
}

public sealed class Recipe : TenantEntity
{
    public Guid? ProductId { get; set; }
    public Guid? OptionValueId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal ProductionUnits { get; set; } = 1m;
    public bool IsActive { get; set; } = true;
}

public sealed class RecipeLine : TenantEntity
{
    public Guid RecipeId { get; set; }
    public Guid IngredientId { get; set; }
    public decimal QuantityPerProductionUnit { get; set; }
}
