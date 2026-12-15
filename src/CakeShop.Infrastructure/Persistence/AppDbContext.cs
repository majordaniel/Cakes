using System.Linq.Expressions;
using CakeShop.Application.Abstractions;
using CakeShop.Domain.Common;
using CakeShop.Domain.Entities;
using CakeShop.Domain.Enums;
using CakeShop.Application.Finance;
using CakeShop.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace CakeShop.Infrastructure.Persistence;

public sealed class AppDbContext : DbContext
{
    private readonly ITenantProvider _tenantProvider;
    private readonly ICurrentUser _currentUser;

    public AppDbContext(DbContextOptions<AppDbContext> options, ITenantProvider tenantProvider, ICurrentUser currentUser) : base(options)
    {
        _tenantProvider = tenantProvider;
        _currentUser = currentUser;
    }

    public Guid? CurrentTenantId => _tenantProvider.TenantId;
    public bool CurrentIsPlatformContext => _tenantProvider.IsPlatformContext;
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<TenantDomain> TenantDomains => Set<TenantDomain>();
    public DbSet<TenantSetting> TenantSettings => Set<TenantSetting>();
    public DbSet<TenantTheme> TenantThemes => Set<TenantTheme>();
    public DbSet<Plan> Plans => Set<Plan>();
    public DbSet<TenantPlan> TenantPlans => Set<TenantPlan>();
    public DbSet<FeatureFlagDefinition> FeatureFlagDefinitions => Set<FeatureFlagDefinition>();
    public DbSet<PlanFeatureFlag> PlanFeatureFlags => Set<PlanFeatureFlag>();
    public DbSet<TenantFeatureFlagOverride> TenantFeatureFlagOverrides => Set<TenantFeatureFlagOverride>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<UserBranch> UserBranches => Set<UserBranch>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<LoginAttempt> LoginAttempts => Set<LoginAttempt>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<ImpersonationSession> ImpersonationSessions => Set<ImpersonationSession>();
    public DbSet<PlatformUserInvite> PlatformUserInvites => Set<PlatformUserInvite>();
    public DbSet<CustomerAccount> CustomerAccounts => Set<CustomerAccount>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<CustomerLogin> CustomerLogins => Set<CustomerLogin>();
    public DbSet<CustomerRefreshToken> CustomerRefreshTokens => Set<CustomerRefreshToken>();
    public DbSet<CustomerOtp> CustomerOtps => Set<CustomerOtp>();
    public DbSet<HubSsoCode> HubSsoCodes => Set<HubSsoCode>();
    public DbSet<CustomerAddress> CustomerAddresses => Set<CustomerAddress>();
    public DbSet<CustomerSpecialDate> CustomerSpecialDates => Set<CustomerSpecialDate>();
    public DbSet<CustomerNotificationPreference> CustomerNotificationPreferences => Set<CustomerNotificationPreference>();
    public DbSet<StaffNotificationPreference> StaffNotificationPreferences => Set<StaffNotificationPreference>();
    public DbSet<CustomerReview> CustomerReviews => Set<CustomerReview>();
    public DbSet<CustomerSupportTicket> CustomerSupportTickets => Set<CustomerSupportTicket>();
    public DbSet<CustomerSupportMessage> CustomerSupportMessages => Set<CustomerSupportMessage>();
    public DbSet<CustomerInAppNotification> CustomerInAppNotifications => Set<CustomerInAppNotification>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<BranchOpeningHours> BranchOpeningHours => Set<BranchOpeningHours>();
    public DbSet<BranchHoliday> BranchHolidays => Set<BranchHoliday>();
    public DbSet<BranchCapacity> BranchCapacities => Set<BranchCapacity>();
    public DbSet<DeliveryZone> DeliveryZones => Set<DeliveryZone>();
    public DbSet<BranchDeliveryZone> BranchDeliveryZones => Set<BranchDeliveryZone>();
    public DbSet<TimeSlot> TimeSlots => Set<TimeSlot>();
    public DbSet<Brand> Brands => Set<Brand>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<ProductCategory> ProductCategories => Set<ProductCategory>();
    public DbSet<OptionGroup> OptionGroups => Set<OptionGroup>();
    public DbSet<OptionValue> OptionValues => Set<OptionValue>();
    public DbSet<OptionValueBranch> OptionValueBranches => Set<OptionValueBranch>();
    public DbSet<AddOn> AddOns => Set<AddOn>();
    public DbSet<ProductAddOn> ProductAddOns => Set<ProductAddOn>();
    public DbSet<BranchProduct> BranchProducts => Set<BranchProduct>();
    public DbSet<CapacityReservation> CapacityReservations => Set<CapacityReservation>();
    public DbSet<Cart> Carts => Set<Cart>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<Coupon> Coupons => Set<Coupon>();
    public DbSet<CouponScope> CouponScopes => Set<CouponScope>();
    public DbSet<CouponRedemption> CouponRedemptions => Set<CouponRedemption>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<OrderItemOption> OrderItemOptions => Set<OrderItemOption>();
    public DbSet<OrderItemAddOn> OrderItemAddOns => Set<OrderItemAddOn>();
    public DbSet<OrderAttachment> OrderAttachments => Set<OrderAttachment>();
    public DbSet<OrderStatusHistory> OrderStatusHistory => Set<OrderStatusHistory>();
    public DbSet<OrderNote> OrderNotes => Set<OrderNote>();
    public DbSet<Sequence> Sequences => Set<Sequence>();
    public DbSet<RefundRecord> RefundRecords => Set<RefundRecord>();
    public DbSet<OrderCancellationRequest> OrderCancellationRequests => Set<OrderCancellationRequest>();
    public DbSet<OrderChangeRequest> OrderChangeRequests => Set<OrderChangeRequest>();
    public DbSet<OrderIssueReport> OrderIssueReports => Set<OrderIssueReport>();
    public DbSet<ProductionTicket> ProductionTickets => Set<ProductionTicket>();
    public DbSet<ProductionStatusHistory> ProductionStatusHistory => Set<ProductionStatusHistory>();
    public DbSet<CollectionRecord> CollectionRecords => Set<CollectionRecord>();
    public DbSet<CollectionSlipPrintLog> CollectionSlipPrintLogs => Set<CollectionSlipPrintLog>();
    public DbSet<Delivery> Deliveries => Set<Delivery>();
    public DbSet<DeliveryStatusHistory> DeliveryStatusHistory => Set<DeliveryStatusHistory>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PaymentTransaction> PaymentTransactions => Set<PaymentTransaction>();
    public DbSet<Receipt> Receipts => Set<Receipt>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<BankAccount> BankAccounts => Set<BankAccount>();
    public DbSet<WalletAccount> WalletAccounts => Set<WalletAccount>();
    public DbSet<WalletTransaction> WalletTransactions => Set<WalletTransaction>();
    public DbSet<LedgerAccount> LedgerAccounts => Set<LedgerAccount>();
    public DbSet<LedgerEntry> LedgerEntries => Set<LedgerEntry>();
    public DbSet<FinancePeriod> FinancePeriods => Set<FinancePeriod>();
    public DbSet<BankStatementImport> BankStatementImports => Set<BankStatementImport>();
    public DbSet<BankStatementLine> BankStatementLines => Set<BankStatementLine>();
    public DbSet<SavedReport> SavedReports => Set<SavedReport>();
    public DbSet<ExpenseCategory> ExpenseCategories => Set<ExpenseCategory>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<CashUp> CashUps => Set<CashUp>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Ingredient> Ingredients => Set<Ingredient>();
    public DbSet<IngredientStock> IngredientStocks => Set<IngredientStock>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<PurchaseOrderLine> PurchaseOrderLines => Set<PurchaseOrderLine>();
    public DbSet<StockTransfer> StockTransfers => Set<StockTransfer>();
    public DbSet<StockTransferLine> StockTransferLines => Set<StockTransferLine>();
    public DbSet<WastageRecord> WastageRecords => Set<WastageRecord>();
    public DbSet<StockCount> StockCounts => Set<StockCount>();
    public DbSet<StockCountLine> StockCountLines => Set<StockCountLine>();
    public DbSet<Recipe> Recipes => Set<Recipe>();
    public DbSet<RecipeLine> RecipeLines => Set<RecipeLine>();
    public DbSet<NotificationTemplate> NotificationTemplates => Set<NotificationTemplate>();
    public DbSet<NotificationLog> NotificationLogs => Set<NotificationLog>();
    public DbSet<CmsBanner> CmsBanners => Set<CmsBanner>();
    public DbSet<CmsPage> CmsPages => Set<CmsPage>();
    public DbSet<CmsFaq> CmsFaqs => Set<CmsFaq>();
    public DbSet<CmsBlogPost> CmsBlogPosts => Set<CmsBlogPost>();
    public DbSet<CmsMenu> CmsMenus => Set<CmsMenu>();
    public DbSet<CmsMenuItem> CmsMenuItems => Set<CmsMenuItem>();
    public DbSet<CmsFeaturedItem> CmsFeaturedItems => Set<CmsFeaturedItem>();
    public DbSet<CmsSiteSettings> CmsSiteSettings => Set<CmsSiteSettings>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TenantConfiguration).Assembly);
        foreach (var type in modelBuilder.Model.GetEntityTypes().Where(t => typeof(BaseEntity).IsAssignableFrom(t.ClrType)))
        {
            var entity = modelBuilder.Entity(type.ClrType);
            entity.HasKey(nameof(BaseEntity.Id));
            entity.Property(nameof(BaseEntity.CreatedBy)).HasMaxLength(200);
            entity.Property(nameof(BaseEntity.UpdatedBy)).HasMaxLength(200);
            var tenantScoped = typeof(ITenantEntity).IsAssignableFrom(type.ClrType);
            var optionallyScoped = typeof(IOptionalTenantEntity).IsAssignableFrom(type.ClrType);
            entity.HasQueryFilter(tenantScoped
                ? CreateTenantAndSoftDeleteFilter(type.ClrType)
                : optionallyScoped
                    ? CreateOptionalTenantAndSoftDeleteFilter(type.ClrType)
                    : CreateSoftDeleteFilter(type.ClrType));
        }
    }

    public override int SaveChanges() => SaveChanges(true);

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        StampAndValidateEntities();
        EnsureFinancePeriodsOpenAsync(false, CancellationToken.None).GetAwaiter().GetResult();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        SaveChangesAsync(true, cancellationToken);

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        StampAndValidateEntities();
        return SaveChangesWithFinancePeriodCheckAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private async Task<int> SaveChangesWithFinancePeriodCheckAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken)
    {
        await EnsureFinancePeriodsOpenAsync(true, cancellationToken);
        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private async Task EnsureFinancePeriodsOpenAsync(bool async, CancellationToken ct)
    {
        var dates = new List<DateOnly>();
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State is EntityState.Unchanged or EntityState.Detached or EntityState.Deleted) continue;
            switch (entry.Entity)
            {
                case Payment payment:
                    dates.Add(DateOnly.FromDateTime(payment.Status == PaymentState.Confirmed
                        ? payment.ConfirmedAtUtc ?? payment.InitiatedAtUtc : payment.InitiatedAtUtc));
                    break;
                case RefundRecord refund:
                    dates.Add(DateOnly.FromDateTime(refund.Status == RefundRecordStatus.Paid
                        ? refund.ProcessedAtUtc ?? DateTime.UtcNow : refund.CreatedAt));
                    break;
                case Expense expense:
                    dates.Add(expense.ExpenseDate);
                    break;
                case LedgerEntry ledger:
                    dates.Add(ledger.EntryDate);
                    break;
            }
        }
        if (dates.Count == 0 || CurrentTenantId is not Guid tenantId) return;
        var periods = FinancePeriods.IgnoreQueryFilters().Where(x => x.TenantId == tenantId && x.IsLocked);
        var locked = false;
        foreach (var date in dates.Distinct())
        {
            var matching = periods.Where(x => x.StartDate <= date && x.EndDate >= date);
            if (async ? await matching.AnyAsync(ct) : matching.Any()) { locked = true; break; }
        }
        if (locked) throw new FinancePeriodLockedException("Payments, refunds, expenses, and ledger postings cannot be saved inside a locked period.");
    }

    private void StampAndValidateEntities()
    {
        var now = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State is EntityState.Detached or EntityState.Unchanged) continue;
            if (entry.Entity is AuditLog auditLog)
            {
                if (entry.State is EntityState.Modified or EntityState.Deleted)
                    throw new InvalidOperationException("Audit log rows are append-only and cannot be edited or deleted.");
                if (entry.State == EntityState.Added)
                {
                    auditLog.ActorUserId ??= Guid.TryParse(_currentUser.RealUserId, out var actorId) ? actorId : null;
                    auditLog.ImpersonatedUserId ??= Guid.TryParse(_currentUser.ImpersonatedUserId, out var impersonatedId) ? impersonatedId : null;
                    auditLog.ImpersonationSessionId ??= Guid.TryParse(_currentUser.ImpersonationSessionId, out var sessionId) ? sessionId : null;
                }
            }
            if (entry.Entity is LedgerEntry && entry.State is EntityState.Modified or EntityState.Deleted)
                throw new InvalidOperationException("Ledger entries are immutable; create a reversing entry to correct a posting.");
            if (entry.State == EntityState.Deleted)
            {
                entry.State = EntityState.Modified;
                entry.Entity.IsDeleted = true;
                entry.Entity.DeletedAt = now;
            }

            if (entry.Entity is ITenantEntity tenantEntity)
            {
                var currentTenantId = _tenantProvider.TenantId;
                if (_tenantProvider.IsPlatformContext && entry.Entity is TenantPlan or TenantFeatureFlagOverride && tenantEntity.TenantId != Guid.Empty)
                {
                    // Platform plan administration writes tenant-owned entitlement rows explicitly by tenant id.
                }
                else
                {
                if (currentTenantId is null)
                    throw new InvalidOperationException("A tenant context is required to write tenant-owned data.");
                if (entry.State == EntityState.Added && tenantEntity.TenantId == Guid.Empty)
                    tenantEntity.TenantId = currentTenantId.Value;
                if (tenantEntity.TenantId != currentTenantId.Value)
                    throw new InvalidOperationException("The entity TenantId does not match the current tenant.");
                }
            }
            else if (entry.Entity is IOptionalTenantEntity optionalTenantEntity)
            {
                var currentTenantId = _tenantProvider.TenantId;
                if (currentTenantId is not null)
                {
                    if (entry.State == EntityState.Added && optionalTenantEntity.TenantId is null)
                        optionalTenantEntity.TenantId = currentTenantId;
                    if (optionalTenantEntity.TenantId != currentTenantId)
                        throw new InvalidOperationException("The entity TenantId does not match the current tenant.");
                }
                else if (!_tenantProvider.IsPlatformContext || optionalTenantEntity.TenantId is not null ||
                         (entry.Entity is User user && user.UserType != UserType.Platform))
                {
                    throw new InvalidOperationException("Platform-scoped records can only be written in the platform context.");
                }
            }

            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = now;
                entry.Entity.CreatedBy = _currentUser.UserId;
                entry.Entity.IsDeleted = false;
                entry.Entity.DeletedAt = null;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
                entry.Entity.UpdatedBy = _currentUser.UserId;
            }
        }
    }

    private LambdaExpression CreateTenantAndSoftDeleteFilter(Type entityType)
    {
        var entity = Expression.Parameter(entityType, "entity");
        var tenantId = Expression.Property(entity, nameof(ITenantEntity.TenantId));
        var isDeleted = Expression.Property(entity, nameof(BaseEntity.IsDeleted));
        var currentTenant = Expression.Property(Expression.Constant(this), nameof(CurrentTenantId));
        var hasTenant = Expression.Property(currentTenant, nameof(Nullable<Guid>.HasValue));
        var nullableEntityTenant = Expression.Convert(tenantId, typeof(Guid?));
        var matchesTenant = Expression.AndAlso(hasTenant, Expression.Equal(nullableEntityTenant, currentTenant));
        var isActive = Expression.Equal(isDeleted, Expression.Constant(false));
        return Expression.Lambda(Expression.AndAlso(matchesTenant, isActive), entity);
    }

    private static LambdaExpression CreateSoftDeleteFilter(Type entityType)
    {
        var entity = Expression.Parameter(entityType, "entity");
        var isDeleted = Expression.Property(entity, nameof(BaseEntity.IsDeleted));
        return Expression.Lambda(Expression.Equal(isDeleted, Expression.Constant(false)), entity);
    }

    private LambdaExpression CreateOptionalTenantAndSoftDeleteFilter(Type entityType)
    {
        var entity = Expression.Parameter(entityType, "entity");
        var tenantId = Expression.Property(entity, nameof(IOptionalTenantEntity.TenantId));
        var isDeleted = Expression.Property(entity, nameof(BaseEntity.IsDeleted));
        var currentTenant = Expression.Property(Expression.Constant(this), nameof(CurrentTenantId));
        var hasCurrentTenant = Expression.Property(currentTenant, nameof(Nullable<Guid>.HasValue));
        var matchesTenant = Expression.AndAlso(hasCurrentTenant, Expression.Equal(tenantId, currentTenant));
        var isPlatformContext = Expression.Property(Expression.Constant(this), nameof(CurrentIsPlatformContext));
        var hasNoEntityTenant = Expression.Not(Expression.Property(tenantId, nameof(Nullable<Guid>.HasValue)));
        var platformRecord = Expression.AndAlso(Expression.Not(hasCurrentTenant),
            Expression.AndAlso(isPlatformContext, hasNoEntityTenant));
        var inScope = Expression.OrElse(matchesTenant, platformRecord);
        var notDeleted = Expression.Equal(isDeleted, Expression.Constant(false));
        return Expression.Lambda(Expression.AndAlso(inScope, notDeleted), entity);
    }
}
