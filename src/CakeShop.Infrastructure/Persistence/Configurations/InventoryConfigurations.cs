using CakeShop.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CakeShop.Infrastructure.Persistence.Configurations;

public sealed class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
{
    public void Configure(EntityTypeBuilder<Supplier> b)
    {
        b.ToTable("Suppliers"); b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.ContactName).HasMaxLength(200); b.Property(x => x.Email).HasMaxLength(320);
        b.Property(x => x.Phone).HasMaxLength(40); b.Property(x => x.Address).HasMaxLength(1000);
        b.HasIndex(x => new { x.TenantId, x.Name });
    }
}

public sealed class IngredientConfiguration : IEntityTypeConfiguration<Ingredient>
{
    public void Configure(EntityTypeBuilder<Ingredient> b)
    {
        b.ToTable("Ingredients", t => { t.HasCheckConstraint("CK_Ingredients_ReorderLevel", "[ReorderLevel] >= 0"); t.HasCheckConstraint("CK_Ingredients_Cost", "[CostPerUnit] >= 0"); });
        b.Property(x => x.Name).HasMaxLength(200).IsRequired(); b.Property(x => x.Unit).HasMaxLength(40).IsRequired();
        b.Property(x => x.ReorderLevel).HasPrecision(18, 3); b.Property(x => x.CostPerUnit).HasPrecision(18, 2); b.Property(x => x.Currency).HasMaxLength(3);
        b.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
    }
}

public sealed class IngredientStockConfiguration : IEntityTypeConfiguration<IngredientStock>
{
    public void Configure(EntityTypeBuilder<IngredientStock> b)
    {
        b.ToTable("IngredientStock", t => t.HasCheckConstraint("CK_IngredientStock_Quantity", "[Quantity] >= 0"));
        b.Property(x => x.Quantity).HasPrecision(18, 3); b.Property(x => x.RowVersion).IsRowVersion();
        b.HasIndex(x => new { x.TenantId, x.BranchId, x.IngredientId }).IsUnique();
        b.HasOne<Branch>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Ingredient>().WithMany().HasForeignKey(x => new { x.TenantId, x.IngredientId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> b)
    {
        b.ToTable("StockMovements", t => t.HasCheckConstraint("CK_StockMovements_Quantity", "[Quantity] <> 0"));
        b.Property(x => x.Type).HasMaxLength(24).IsRequired(); b.Property(x => x.Reference).HasMaxLength(100).IsRequired();
        b.Property(x => x.Note).HasMaxLength(1000); b.Property(x => x.Quantity).HasPrecision(18, 3);
        b.HasIndex(x => new { x.TenantId, x.BranchId, x.IngredientId, x.MovedAtUtc });
        b.HasOne<Branch>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Ingredient>().WithMany().HasForeignKey(x => new { x.TenantId, x.IngredientId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PurchaseOrderConfiguration : IEntityTypeConfiguration<PurchaseOrder>
{
    public void Configure(EntityTypeBuilder<PurchaseOrder> b)
    {
        b.ToTable("PurchaseOrders"); b.Property(x => x.Number).HasMaxLength(40).IsRequired(); b.Property(x => x.Status).HasMaxLength(24).IsRequired(); b.Property(x => x.Note).HasMaxLength(1000);
        b.HasIndex(x => new { x.TenantId, x.Number }).IsUnique(); b.HasIndex(x => new { x.TenantId, x.BranchId, x.OrderedDate });
        b.HasOne<Branch>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Supplier>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PurchaseOrderLineConfiguration : IEntityTypeConfiguration<PurchaseOrderLine>
{
    public void Configure(EntityTypeBuilder<PurchaseOrderLine> b)
    {
        b.ToTable("PurchaseOrderLines", t => { t.HasCheckConstraint("CK_PurchaseOrderLines_Quantities", "[QuantityOrdered] > 0 AND [QuantityReceived] >= 0 AND [QuantityReceived] <= [QuantityOrdered]"); t.HasCheckConstraint("CK_PurchaseOrderLines_Cost", "[UnitCost] >= 0"); });
        b.Property(x => x.QuantityOrdered).HasPrecision(18, 3); b.Property(x => x.QuantityReceived).HasPrecision(18, 3); b.Property(x => x.UnitCost).HasPrecision(18, 2);
        b.HasOne<PurchaseOrder>().WithMany().HasForeignKey(x => new { x.TenantId, x.PurchaseOrderId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Ingredient>().WithMany().HasForeignKey(x => new { x.TenantId, x.IngredientId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class StockTransferConfiguration : IEntityTypeConfiguration<StockTransfer>
{
    public void Configure(EntityTypeBuilder<StockTransfer> b)
    {
        b.ToTable("StockTransfers"); b.Property(x => x.Status).HasMaxLength(24).IsRequired(); b.Property(x => x.DiscrepancyNote).HasMaxLength(1000);
        b.HasIndex(x => new { x.TenantId, x.FromBranchId, x.Status, x.CreatedAtUtc }); b.HasIndex(x => new { x.TenantId, x.ToBranchId, x.Status, x.CreatedAtUtc });
        b.HasOne<Branch>().WithMany().HasForeignKey(x => new { x.TenantId, x.FromBranchId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Branch>().WithMany().HasForeignKey(x => new { x.TenantId, x.ToBranchId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class StockTransferLineConfiguration : IEntityTypeConfiguration<StockTransferLine>
{
    public void Configure(EntityTypeBuilder<StockTransferLine> b)
    {
        b.ToTable("StockTransferLines", t => { t.HasCheckConstraint("CK_StockTransferLines_QuantitySent", "[QuantitySent] > 0"); t.HasCheckConstraint("CK_StockTransferLines_QuantityReceived", "[QuantityReceived] IS NULL OR [QuantityReceived] >= 0"); });
        b.Property(x => x.QuantitySent).HasPrecision(18, 3); b.Property(x => x.QuantityReceived).HasPrecision(18, 3);
        b.HasOne<StockTransfer>().WithMany().HasForeignKey(x => new { x.TenantId, x.StockTransferId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Ingredient>().WithMany().HasForeignKey(x => new { x.TenantId, x.IngredientId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class WastageRecordConfiguration : IEntityTypeConfiguration<WastageRecord>
{
    public void Configure(EntityTypeBuilder<WastageRecord> b)
    {
        b.ToTable("WastageRecords", t => t.HasCheckConstraint("CK_WastageRecords_Quantity", "[Quantity] > 0"));
        b.Property(x => x.Quantity).HasPrecision(18, 3); b.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
        b.HasIndex(x => new { x.TenantId, x.BranchId, x.WastedOn });
        b.HasOne<Branch>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Ingredient>().WithMany().HasForeignKey(x => new { x.TenantId, x.IngredientId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class StockCountConfiguration : IEntityTypeConfiguration<StockCount>
{
    public void Configure(EntityTypeBuilder<StockCount> b)
    {
        b.ToTable("StockCounts"); b.Property(x => x.Status).HasMaxLength(24).IsRequired(); b.Property(x => x.Note).HasMaxLength(1000);
        b.HasIndex(x => new { x.TenantId, x.BranchId, x.CountDate });
        b.HasOne<Branch>().WithMany().HasForeignKey(x => new { x.TenantId, x.BranchId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class StockCountLineConfiguration : IEntityTypeConfiguration<StockCountLine>
{
    public void Configure(EntityTypeBuilder<StockCountLine> b)
    {
        b.ToTable("StockCountLines", t => { t.HasCheckConstraint("CK_StockCountLines_Expected", "[ExpectedQuantity] >= 0"); t.HasCheckConstraint("CK_StockCountLines_Counted", "[CountedQuantity] >= 0"); });
        b.Property(x => x.ExpectedQuantity).HasPrecision(18, 3); b.Property(x => x.CountedQuantity).HasPrecision(18, 3);
        b.Ignore(x => x.Variance);
        b.HasOne<StockCount>().WithMany().HasForeignKey(x => new { x.TenantId, x.StockCountId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Ingredient>().WithMany().HasForeignKey(x => new { x.TenantId, x.IngredientId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class RecipeConfiguration : IEntityTypeConfiguration<Recipe>
{
    public void Configure(EntityTypeBuilder<Recipe> b)
    {
        b.ToTable("Recipes", t => t.HasCheckConstraint("CK_Recipes_ProductionUnits", "[ProductionUnits] > 0"));
        b.Property(x => x.Name).HasMaxLength(200).IsRequired(); b.Property(x => x.ProductionUnits).HasPrecision(18, 3);
        b.HasIndex(x => new { x.TenantId, x.ProductId, x.OptionValueId });
        b.HasOne<Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<OptionValue>().WithMany().HasForeignKey(x => new { x.TenantId, x.OptionValueId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class RecipeLineConfiguration : IEntityTypeConfiguration<RecipeLine>
{
    public void Configure(EntityTypeBuilder<RecipeLine> b)
    {
        b.ToTable("RecipeLines", t => t.HasCheckConstraint("CK_RecipeLines_Quantity", "[QuantityPerProductionUnit] > 0"));
        b.Property(x => x.QuantityPerProductionUnit).HasPrecision(18, 3);
        b.HasOne<Recipe>().WithMany().HasForeignKey(x => new { x.TenantId, x.RecipeId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Ingredient>().WithMany().HasForeignKey(x => new { x.TenantId, x.IngredientId }).HasPrincipalKey(x => new { x.TenantId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}
