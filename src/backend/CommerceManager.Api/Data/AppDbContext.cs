using CommerceManager.Api;
using CommerceManager.Api.Finance;
using CommerceManager.Api.Catalog;
using CommerceManager.Api.Purchasing;
using CommerceManager.Api.Inventory;
using CommerceManager.Api.Production;
using CommerceManager.Api.Pricing;
using CommerceManager.Api.Alerts;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CommerceManager.Api.Data;

public sealed class AppUser : IdentityUser
{
    public string? FullName { get; set; }
}

public sealed class Company
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Name { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public CompanySettings Settings { get; set; } = new();
}
public sealed class CompanySettings
{
    public Guid CompanyId { get; set; }
    public string Currency { get; set; } = "BRL";
    public string TimeZone { get; set; } = "America/Sao_Paulo";
    public Company Company { get; set; } = null!;
}
public sealed class UserCompany
{
    public required string UserId { get; set; }
    public Guid CompanyId { get; set; }
    public string Role { get; set; } = "Owner";
    public AppUser User { get; set; } = null!;
    public Company Company { get; set; } = null!;
}
public sealed class AuditLog
{
    public long Id { get; set; }
    public required string UserId { get; set; }
    public Guid CompanyId { get; set; }
    public required string Action { get; set; }
    public DateTimeOffset OccurredAt { get; set; } = DateTimeOffset.UtcNow;
    public Company Company { get; set; } = null!;
}
public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<AppUser>(options)
{
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<CompanySettings> CompanySettings => Set<CompanySettings>();
    public DbSet<UserCompany> UserCompanies => Set<UserCompany>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);
        model.Entity<AppUser>().Property(x => x.FullName).HasMaxLength(160);
        model.Entity<ProductionConsumption>(e => { e.Property(x => x.Quantity).HasPrecision(16, 4); e.Property(x => x.Waste).HasPrecision(16, 4); e.HasIndex(x => new { x.CompanyId, x.CompletionId, x.ProductId }).IsUnique(); e.HasOne<ProductionCompletion>().WithMany().HasForeignKey(x => new { x.CompanyId, x.CompletionId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); e.HasOne<Product>().WithMany().HasForeignKey(x => new { x.CompanyId, x.ProductId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); });
        model.Entity<RecipeVersion>(e => { e.HasIndex(x => new { x.CompanyId, x.OperationId }).IsUnique().HasFilter("[OperationId] IS NOT NULL"); e.Property(x => x.RequestHash).HasMaxLength(64); e.HasAlternateKey(x => new { x.CompanyId, x.Id }); e.HasIndex(x => new { x.CompanyId, x.ProductId, x.Version }).IsUnique(); e.Property(x => x.Yield).HasPrecision(16, 4); e.Property(x => x.PlannedLossPercent).HasPrecision(5, 2); e.Property(x => x.CreatedBy).HasMaxLength(450); e.HasOne<Product>().WithMany().HasForeignKey(x => new { x.CompanyId, x.ProductId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); });
        model.Entity<RecipeComponent>(e => { e.HasIndex(x => new { x.CompanyId, x.RecipeId, x.ProductId }).IsUnique(); e.Property(x => x.Quantity).HasPrecision(16, 4); e.Property(x => x.Unit).HasMaxLength(10); e.HasOne<RecipeVersion>().WithMany().HasForeignKey(x => new { x.CompanyId, x.RecipeId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); e.HasOne<Product>().WithMany().HasForeignKey(x => new { x.CompanyId, x.ProductId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); });
        model.Entity<ProductionOrder>(e => { e.HasAlternateKey(x => new { x.CompanyId, x.Id }); e.HasIndex(x => new { x.CompanyId, x.OperationId }).IsUnique(); e.Property(x => x.PlannedQuantity).HasPrecision(16, 4); e.Property(x => x.RequestHash).HasMaxLength(64); e.Property(x => x.Status).HasMaxLength(20); e.Property(x => x.CreatedBy).HasMaxLength(450); e.HasOne<RecipeVersion>().WithMany().HasForeignKey(x => new { x.CompanyId, x.RecipeId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); e.HasOne<Product>().WithMany().HasForeignKey(x => new { x.CompanyId, x.ProductId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); });
        model.Entity<ProductionCompletion>(e => { e.HasAlternateKey(x => new { x.CompanyId, x.Id }); e.HasIndex(x => new { x.CompanyId, x.OperationId }).IsUnique(); e.HasIndex(x => new { x.CompanyId, x.OrderId }).IsUnique(); e.Property(x => x.Quantity).HasPrecision(16, 4); e.Property(x => x.TotalCost).HasPrecision(18, 2); e.Property(x => x.RequestHash).HasMaxLength(64); e.Property(x => x.CreatedBy).HasMaxLength(450); e.HasOne<ProductionOrder>().WithMany().HasForeignKey(x => new { x.CompanyId, x.OrderId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); });
        model.Entity<InventoryAdjustment>(e => { e.Property(x => x.ExpectedBalance).HasPrecision(16, 4); e.Property(x => x.PhysicalQuantity).HasPrecision(16, 4); e.HasIndex(x => new { x.CompanyId, x.OperationId }).IsUnique(); e.Property(x => x.Quantity).HasPrecision(16, 4); e.Property(x => x.RequestHash).HasMaxLength(64); e.Property(x => x.Reason).HasMaxLength(500); e.Property(x => x.CreatedBy).HasMaxLength(450); e.HasOne<Product>().WithMany().HasForeignKey(x => new { x.CompanyId, x.ProductId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); e.ToTable(t => t.HasCheckConstraint("CK_InventoryAdjustment_Quantity", "[Quantity] <> 0 OR [ExpectedBalance] IS NOT NULL")); });
        model.Entity<ReceiptReversal>(e => { e.HasIndex(x => new { x.CompanyId, x.ReceiptId }).IsUnique(); e.HasIndex(x => new { x.CompanyId, x.OperationId }).IsUnique(); e.Property(x => x.RequestHash).HasMaxLength(64); e.Property(x => x.Reason).HasMaxLength(500); e.Property(x => x.CreatedBy).HasMaxLength(450); e.HasOne<GoodsReceipt>().WithMany().HasForeignKey(x => new { x.CompanyId, x.ReceiptId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); });
        model.Entity<GoodsReceipt>(e => { e.HasAlternateKey(x => new { x.CompanyId, x.Id }); e.HasIndex(x => new { x.CompanyId, x.OperationId }).IsUnique(); e.Property(x => x.RequestHash).HasMaxLength(64); e.Property(x => x.CreatedBy).HasMaxLength(450); e.HasOne<PurchaseOrder>().WithMany().HasForeignKey(x => new { x.CompanyId, x.OrderId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); });
        model.Entity<InventoryLot>(e => { e.HasAlternateKey(x => new { x.CompanyId, x.Id }); e.Property(x => x.Batch).HasMaxLength(100); e.Property(x => x.QuantityReceived).HasPrecision(16, 4); e.Property(x => x.AcquisitionCost).HasPrecision(18, 2); e.HasOne<Product>().WithMany().HasForeignKey(x => new { x.CompanyId, x.ProductId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); e.HasOne<GoodsReceipt>().WithMany().HasForeignKey(x => new { x.CompanyId, x.ReceiptId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); e.HasOne<PurchaseOrderLine>().WithMany().HasForeignKey(x => new { x.CompanyId, x.OrderLineId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); e.ToTable(t => { t.HasCheckConstraint("CK_InventoryLot_Quantity", "[QuantityReceived] > 0"); t.HasCheckConstraint("CK_InventoryLot_Cost", "[AcquisitionCost] >= 0"); }); });
        model.Entity<StockMovement>(e => { e.HasIndex(x => new { x.CompanyId, x.LotId, x.SourceId, x.MovementType }).IsUnique(); e.Property(x => x.Quantity).HasPrecision(16, 4); e.Property(x => x.TotalCost).HasPrecision(18, 2); e.Property(x => x.MovementType).HasMaxLength(30); e.Property(x => x.CreatedBy).HasMaxLength(450); e.HasOne<InventoryLot>().WithMany().HasForeignKey(x => new { x.CompanyId, x.LotId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); e.ToTable(t => t.HasCheckConstraint("CK_StockMovement_Quantity", "[Quantity] <> 0")); });
        model.Entity<PurchaseCancellation>(e => { e.HasIndex(x => new { x.CompanyId, x.OperationId }).IsUnique(); e.HasIndex(x => new { x.CompanyId, x.OrderId }).IsUnique(); e.Property(x => x.RequestHash).HasMaxLength(64); e.Property(x => x.Reason).HasMaxLength(500); e.Property(x => x.CreatedBy).HasMaxLength(450); e.HasOne<PurchaseOrder>().WithMany().HasForeignKey(x => new { x.CompanyId, x.OrderId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); });
        model.Entity<PurchaseInstallment>(e => { e.HasAlternateKey(x => new { x.CompanyId, x.Id }); e.HasIndex(x => new { x.CompanyId, x.OrderId, x.Sequence }).IsUnique(); e.Property(x => x.Amount).HasPrecision(18, 2); e.HasOne<PurchaseOrder>().WithMany().HasForeignKey(x => new { x.CompanyId, x.OrderId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); e.ToTable(t => t.HasCheckConstraint("CK_PurchaseInstallment_Amount", "[Amount] > 0")); });
        model.Entity<PurchaseFinanceLink>(e => { e.HasIndex(x => new { x.CompanyId, x.OrderId }).IsUnique(); e.HasIndex(x => new { x.CompanyId, x.OperationId }).IsUnique(); e.HasIndex(x => new { x.CompanyId, x.ExpenditureId }).IsUnique().HasFilter("[ExpenditureId] IS NOT NULL AND [DetachedAt] IS NULL"); e.Property(x => x.PaymentSource).HasMaxLength(16); e.Property(x => x.RequestHash).HasMaxLength(64); e.Property(x => x.CreatedBy).HasMaxLength(450); e.HasOne<PurchaseOrder>().WithMany().HasForeignKey(x => new { x.CompanyId, x.OrderId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); e.HasOne<InitialExpenditure>().WithMany().HasForeignKey(x => new { x.CompanyId, x.ExpenditureId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); });
        model.Entity<PurchasePayment>(e => { e.HasIndex(x => new { x.CompanyId, x.OperationId }).IsUnique(); e.HasIndex(x => new { x.CompanyId, x.ExpenditureId }).IsUnique(); e.Property(x => x.Amount).HasPrecision(18, 2); e.Property(x => x.CreatedBy).HasMaxLength(450); e.HasOne<PurchaseInstallment>().WithMany().HasForeignKey(x => new { x.CompanyId, x.InstallmentId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); e.HasOne<PurchaseOrder>().WithMany().HasForeignKey(x => new { x.CompanyId, x.OrderId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); e.HasOne<InitialExpenditure>().WithMany().HasForeignKey(x => new { x.CompanyId, x.ExpenditureId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); e.ToTable(t => t.HasCheckConstraint("CK_PurchasePayment_Amount", "[Amount] > 0")); });
        model.Entity<PurchaseOrder>(e => { e.HasAlternateKey(x => new { x.CompanyId, x.Id }); e.HasIndex(x => new { x.CompanyId, x.OperationId }).IsUnique(); e.Property(x => x.RequestHash).HasMaxLength(64); e.Property(x => x.Reference).HasMaxLength(200); e.Property(x => x.Notes).HasMaxLength(2000); e.Property(x => x.Status).HasMaxLength(20); e.Property(x => x.CreatedBy).HasMaxLength(450); e.Property(x => x.AdditionalCosts).HasPrecision(18, 2); e.Property(x => x.Total).HasPrecision(18, 2); e.HasOne<Supplier>().WithMany().HasForeignKey(x => new { x.CompanyId, x.SupplierId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); e.ToTable(t => { t.HasCheckConstraint("CK_PurchaseOrder_Total", "[Total] >= 0"); t.HasCheckConstraint("CK_PurchaseOrder_Costs", "[AdditionalCosts] >= 0"); }); });
        model.Entity<PurchaseOrderLine>(e => { e.HasAlternateKey(x => new { x.CompanyId, x.Id }); e.Property(x => x.Quantity).HasPrecision(16, 4); e.Property(x => x.UnitPrice).HasPrecision(18, 2); e.Property(x => x.Discount).HasPrecision(18, 2); e.Property(x => x.AllocatedCost).HasPrecision(18, 2); e.Property(x => x.TotalCost).HasPrecision(18, 2); e.HasIndex(x => new { x.CompanyId, x.OrderId, x.ProductId }).IsUnique(); e.HasOne<PurchaseOrder>().WithMany().HasForeignKey(x => new { x.CompanyId, x.OrderId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); e.HasOne<Product>().WithMany().HasForeignKey(x => new { x.CompanyId, x.ProductId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); e.ToTable(t => { t.HasCheckConstraint("CK_PurchaseLine_Quantity", "[Quantity] > 0"); t.HasCheckConstraint("CK_PurchaseLine_Amounts", "[UnitPrice] >= 0 AND [Discount] >= 0 AND [AllocatedCost] >= 0 AND [TotalCost] >= 0"); }); });
        model.Entity<AlertEvent>(e => { e.HasIndex(x => new { x.CompanyId, x.ProductId, x.SubjectId, x.Kind }).IsUnique().HasFilter("[ResolvedAt] IS NULL"); e.Property(x => x.Kind).HasMaxLength(32); e.Property(x => x.Message).HasMaxLength(500); e.Property(x => x.AcknowledgedBy).HasMaxLength(450); e.HasOne<Product>().WithMany().HasForeignKey(x => new { x.CompanyId, x.ProductId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); });
        model.Entity<PricingPolicy>(e => { e.HasIndex(x => new { x.CompanyId, x.ProductId }).IsUnique(); e.Property(x => x.Method).HasMaxLength(16); e.Property(x => x.TargetMargin).HasPrecision(5, 2); e.Property(x => x.FeePercent).HasPrecision(5, 2); e.Property(x => x.TaxPercent).HasPrecision(5, 2); e.Property(x => x.MinimumMargin).HasPrecision(5, 2); e.Property(x => x.CostIncreasePercent).HasPrecision(5, 2); e.Property(x => x.UpdatedBy).HasMaxLength(450); e.HasOne<Product>().WithMany().HasForeignKey(x => new { x.CompanyId, x.ProductId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); });
        model.Entity<PriceChangeOperation>(e => { e.HasIndex(x => new { x.CompanyId, x.OperationId }).IsUnique(); e.Property(x => x.Price).HasPrecision(18, 2); e.Property(x => x.Method).HasMaxLength(16); e.Property(x => x.Reason).HasMaxLength(500); e.HasOne<Product>().WithMany().HasForeignKey(x => new { x.CompanyId, x.ProductId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); e.HasOne<ProductPriceHistory>().WithMany().HasForeignKey(x => new { x.CompanyId, x.HistoryId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); });
        model.Entity<ProductPriceHistory>(e => { e.HasAlternateKey(x => new { x.CompanyId, x.Id }); e.Property(x => x.Method).HasMaxLength(16).HasDefaultValue("Manual"); e.Property(x => x.Reason).HasMaxLength(500); e.Property(x => x.PreviousPrice).HasPrecision(18, 2); e.Property(x => x.NewPrice).HasPrecision(18, 2); e.Property(x => x.ChangedBy).HasMaxLength(450); e.HasIndex(x => new { x.CompanyId, x.ProductId, x.ChangedAt }); e.HasOne<Product>().WithMany().HasForeignKey(x => new { x.CompanyId, x.ProductId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); });
        model.Entity<ProductSupplier>(e => { e.HasKey(x => new { x.CompanyId, x.ProductId, x.SupplierId }); e.HasOne<Product>().WithMany().HasForeignKey(x => new { x.CompanyId, x.ProductId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); e.HasOne<Supplier>().WithMany().HasForeignKey(x => new { x.CompanyId, x.SupplierId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); });
        model.Entity<ProductCategory>(e => { e.HasAlternateKey(x => new { x.CompanyId, x.Id }); e.Property(x => x.Name).HasMaxLength(120).IsRequired(); e.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict); });
        model.Entity<Supplier>(e => { e.HasAlternateKey(x => new { x.CompanyId, x.Id }); e.Property(x => x.TaxIdentifier).HasMaxLength(14); e.Property(x => x.Name).HasMaxLength(160).IsRequired(); e.Property(x => x.LegalName).HasMaxLength(160); e.Property(x => x.Email).HasMaxLength(256); e.Property(x => x.Phone).HasMaxLength(40); e.Property(x => x.Address).HasMaxLength(500); e.Property(x => x.Notes).HasMaxLength(2000); e.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict); });
        model.Entity<Product>(e => { e.HasAlternateKey(x => new { x.CompanyId, x.Id }); e.Property(x => x.Sku).HasMaxLength(64).IsRequired(); e.Property(x => x.Name).HasMaxLength(160).IsRequired(); e.Property(x => x.Description).HasMaxLength(1000); e.Property(x => x.Type).HasMaxLength(20).IsRequired(); e.Property(x => x.Unit).HasMaxLength(10).IsRequired(); e.Property(x => x.Barcode).HasMaxLength(64); e.Property(x => x.Price).HasPrecision(18, 2); e.Property(x => x.MinimumStock).HasPrecision(16, 4); e.Property(x => x.DesiredStock).HasPrecision(16, 4); e.HasIndex(x => new { x.CompanyId, x.Sku }).IsUnique(); e.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict); e.HasOne<ProductCategory>().WithMany().HasForeignKey(x => new { x.CompanyId, x.CategoryId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); });
        model.Entity<OpeningBalance>(e => { e.HasIndex(x => x.CompanyId).IsUnique(); e.Property(x => x.Amount).HasPrecision(18, 2); e.Property(x => x.Reason).HasMaxLength(500); e.Property(x => x.CreatedBy).HasMaxLength(450); e.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict); e.ToTable(t => t.HasCheckConstraint("CK_OpeningBalance_Amount", "[Amount] > 0")); });
        model.Entity<FinancialReversal>(e =>
        {
            e.HasIndex(x => new { x.CompanyId, x.OperationId }).IsUnique(); e.HasIndex(x => new { x.CompanyId, x.SourceType, x.SourceId }).IsUnique();
            e.Property(x => x.SourceType).HasMaxLength(32); e.Property(x => x.Amount).HasPrecision(18, 2); e.Property(x => x.Reason).HasMaxLength(500); e.Property(x => x.CreatedBy).HasMaxLength(450);
            e.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.ContributionSourceId).HasComputedColumnSql("CASE WHEN [SourceType] = N'contribution' THEN [SourceId] ELSE NULL END", stored: true);
            e.Property(x => x.ExpenditureSourceId).HasComputedColumnSql("CASE WHEN [SourceType] = N'expenditure' THEN [SourceId] ELSE NULL END", stored: true);
            e.Property(x => x.SettlementSourceId).HasComputedColumnSql("CASE WHEN [SourceType] = N'settlement' THEN [SourceId] ELSE NULL END", stored: true);
            e.HasOne<CapitalContribution>().WithMany().HasForeignKey(x => new { x.CompanyId, x.ContributionSourceId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<InitialExpenditure>().WithMany().HasForeignKey(x => new { x.CompanyId, x.ExpenditureSourceId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ReimbursementSettlement>().WithMany().HasForeignKey(x => new { x.CompanyId, x.SettlementSourceId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => { t.HasCheckConstraint("CK_FinancialReversal_Amount", "[Amount] > 0"); t.HasCheckConstraint("CK_FinancialReversal_SourceType", "[SourceType] IN (N'contribution', N'expenditure', N'settlement')"); });
        });
        model.Entity<InitialExpenditure>(e =>
        {
            e.HasAlternateKey(x => new { x.CompanyId, x.Id }); e.HasIndex(x => new { x.CompanyId, x.OperationId }).IsUnique();
            e.Property(x => x.Amount).HasPrecision(18, 2); e.Property(x => x.Description).HasMaxLength(500); e.Property(x => x.Category).HasMaxLength(60); e.Property(x => x.EconomicNature).HasMaxLength(60); e.Property(x => x.PaymentSource).HasMaxLength(16); e.Property(x => x.Reference).HasMaxLength(200); e.Property(x => x.CreatedBy).HasMaxLength(450);
            e.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<BusinessPartner>().WithMany().HasForeignKey(x => new { x.CompanyId, x.PartnerId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => { t.HasCheckConstraint("CK_InitialExpenditure_Amount", "[Amount] > 0"); t.HasCheckConstraint("CK_InitialExpenditure_Source", "([PaymentSource] = 'Partner' AND [PartnerId] IS NOT NULL) OR ([PaymentSource] = 'Company' AND [PartnerId] IS NULL)"); });
        });
        model.Entity<ReimbursementSettlement>(e =>
        {
            e.HasAlternateKey(x => new { x.CompanyId, x.Id });
            e.HasIndex(x => new { x.CompanyId, x.OperationId }).IsUnique(); e.Property(x => x.Amount).HasPrecision(18, 2); e.Property(x => x.CreatedBy).HasMaxLength(450);
            e.HasOne<InitialExpenditure>().WithMany().HasForeignKey(x => new { x.CompanyId, x.ExpenditureId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("CK_ReimbursementSettlement_Amount", "[Amount] > 0"));
        });
        model.Entity<CapitalContribution>(e =>
        {
            e.HasAlternateKey(x => new { x.CompanyId, x.Id });
            e.HasIndex(x => new { x.CompanyId, x.OperationId }).IsUnique();
            e.Property(x => x.Amount).HasPrecision(18, 2); e.Property(x => x.Description).HasMaxLength(500).IsRequired(); e.Property(x => x.Reference).HasMaxLength(200); e.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
            e.HasOne<BusinessPartner>().WithMany().HasForeignKey(x => new { x.CompanyId, x.PartnerId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("CK_Contribution_Amount", "[Amount] > 0"));
        });
        model.Entity<ContributionCashEntry>(e =>
        {
            e.HasIndex(x => new { x.CompanyId, x.ContributionId }).IsUnique();
            e.Property(x => x.Amount).HasPrecision(18, 2); e.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
            e.HasOne<CapitalContribution>().WithMany().HasForeignKey(x => new { x.CompanyId, x.ContributionId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("CK_ContributionCashEntry_Amount", "[Amount] > 0"));
        });
        model.Entity<PartnerCreationRequest>(e =>
        {
            e.HasIndex(x => new { x.CompanyId, x.OperationId }).IsUnique(); e.Property(x => x.RequestHash).HasMaxLength(64).IsRequired();
            e.HasOne<BusinessPartner>().WithMany().HasForeignKey(x => new { x.CompanyId, x.PartnerId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<PartnerDeactivation>(e => { e.Property(x => x.Reason).HasMaxLength(500); e.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired(); e.HasOne<BusinessPartner>().WithMany().HasForeignKey(x => new { x.CompanyId, x.PartnerId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict); e.HasIndex(x => new { x.CompanyId, x.PartnerId, x.CreatedAt }); });
        model.Entity<BusinessPartner>(e => { e.Property(x => x.PersonType).HasMaxLength(16).IsRequired(); e.Property(x => x.Name).HasMaxLength(160).IsRequired(); e.Property(x => x.DisplayName).HasMaxLength(160); e.Property(x => x.TaxIdentifier).HasMaxLength(14); e.Property(x => x.Email).HasMaxLength(256); e.Property(x => x.Phone).HasMaxLength(40); e.Property(x => x.Notes).HasMaxLength(2000); e.Property(x => x.DeactivationReason).HasMaxLength(500); e.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict); e.HasIndex(x => new { x.CompanyId, x.TaxIdentifier }).IsUnique().HasFilter("[Active] = 1 AND [TaxIdentifier] IS NOT NULL"); });
        model.Entity<Company>(e => { e.Property(x => x.Name).HasMaxLength(160).IsRequired(); });
        model.Entity<CompanySettings>(e =>
        {
            e.HasKey(x => x.CompanyId);
            e.Property(x => x.Currency).HasMaxLength(3).IsRequired();
            e.Property(x => x.TimeZone).HasMaxLength(100).IsRequired();
            e.HasOne(x => x.Company).WithOne(x => x.Settings).HasForeignKey<CompanySettings>(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<UserCompany>(e =>
        {
            e.HasKey(x => new { x.UserId, x.CompanyId });
            e.HasIndex(x => x.CompanyId);
            e.Property(x => x.Role).HasMaxLength(32).IsRequired();
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<AuditLog>(e =>
        {
            e.Property(x => x.UserId).HasMaxLength(450).IsRequired();
            e.Property(x => x.Action).HasMaxLength(100).IsRequired();
            e.HasIndex(x => new { x.CompanyId, x.OccurredAt });
            e.HasOne(x => x.Company).WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
