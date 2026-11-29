using CommerceManager.Api;
using CommerceManager.Api.Finance;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CommerceManager.Api.Data;

public sealed class AppUser : IdentityUser;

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
        model.Entity<OpeningBalance>(e => { e.HasIndex(x => x.CompanyId).IsUnique(); e.Property(x => x.Amount).HasPrecision(18,2); e.Property(x => x.Reason).HasMaxLength(500); e.Property(x => x.CreatedBy).HasMaxLength(450); e.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict); e.ToTable(t => t.HasCheckConstraint("CK_OpeningBalance_Amount", "[Amount] > 0")); });
        model.Entity<FinancialReversal>(e => {
            e.HasIndex(x => new { x.CompanyId, x.OperationId }).IsUnique(); e.HasIndex(x => new { x.CompanyId, x.SourceType, x.SourceId }).IsUnique();
            e.Property(x => x.SourceType).HasMaxLength(32); e.Property(x => x.Amount).HasPrecision(18,2); e.Property(x => x.Reason).HasMaxLength(500); e.Property(x => x.CreatedBy).HasMaxLength(450);
            e.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.ContributionSourceId).HasComputedColumnSql("CASE WHEN [SourceType] = N'contribution' THEN [SourceId] ELSE NULL END", stored: true);
            e.Property(x => x.ExpenditureSourceId).HasComputedColumnSql("CASE WHEN [SourceType] = N'expenditure' THEN [SourceId] ELSE NULL END", stored: true);
            e.Property(x => x.SettlementSourceId).HasComputedColumnSql("CASE WHEN [SourceType] = N'settlement' THEN [SourceId] ELSE NULL END", stored: true);
            e.HasOne<CapitalContribution>().WithMany().HasForeignKey(x => new { x.CompanyId, x.ContributionSourceId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<InitialExpenditure>().WithMany().HasForeignKey(x => new { x.CompanyId, x.ExpenditureSourceId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ReimbursementSettlement>().WithMany().HasForeignKey(x => new { x.CompanyId, x.SettlementSourceId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => { t.HasCheckConstraint("CK_FinancialReversal_Amount", "[Amount] > 0"); t.HasCheckConstraint("CK_FinancialReversal_SourceType", "[SourceType] IN (N'contribution', N'expenditure', N'settlement')"); });
        });
        model.Entity<InitialExpenditure>(e => {
            e.HasAlternateKey(x => new { x.CompanyId, x.Id }); e.HasIndex(x => new { x.CompanyId, x.OperationId }).IsUnique();
            e.Property(x => x.Amount).HasPrecision(18,2); e.Property(x => x.Description).HasMaxLength(500); e.Property(x => x.Category).HasMaxLength(60); e.Property(x => x.EconomicNature).HasMaxLength(60); e.Property(x => x.PaymentSource).HasMaxLength(16); e.Property(x => x.Reference).HasMaxLength(200); e.Property(x => x.CreatedBy).HasMaxLength(450);
            e.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<BusinessPartner>().WithMany().HasForeignKey(x => new { x.CompanyId, x.PartnerId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => { t.HasCheckConstraint("CK_InitialExpenditure_Amount", "[Amount] > 0"); t.HasCheckConstraint("CK_InitialExpenditure_Source", "([PaymentSource] = 'Partner' AND [PartnerId] IS NOT NULL) OR ([PaymentSource] = 'Company' AND [PartnerId] IS NULL)"); });
        });
        model.Entity<ReimbursementSettlement>(e => {
            e.HasAlternateKey(x => new { x.CompanyId, x.Id });
            e.HasIndex(x => new { x.CompanyId, x.OperationId }).IsUnique(); e.Property(x => x.Amount).HasPrecision(18,2); e.Property(x => x.CreatedBy).HasMaxLength(450);
            e.HasOne<InitialExpenditure>().WithMany().HasForeignKey(x => new { x.CompanyId, x.ExpenditureId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("CK_ReimbursementSettlement_Amount", "[Amount] > 0"));
        });
        model.Entity<CapitalContribution>(e => {
            e.HasAlternateKey(x => new { x.CompanyId, x.Id });
            e.HasIndex(x => new { x.CompanyId, x.OperationId }).IsUnique();
            e.Property(x => x.Amount).HasPrecision(18,2); e.Property(x => x.Description).HasMaxLength(500).IsRequired(); e.Property(x => x.Reference).HasMaxLength(200); e.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
            e.HasOne<BusinessPartner>().WithMany().HasForeignKey(x => new { x.CompanyId, x.PartnerId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("CK_Contribution_Amount", "[Amount] > 0"));
        });
        model.Entity<ContributionCashEntry>(e => {
            e.HasIndex(x => new { x.CompanyId, x.ContributionId }).IsUnique();
            e.Property(x => x.Amount).HasPrecision(18,2); e.Property(x => x.CreatedBy).HasMaxLength(450).IsRequired();
            e.HasOne<CapitalContribution>().WithMany().HasForeignKey(x => new { x.CompanyId, x.ContributionId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("CK_ContributionCashEntry_Amount", "[Amount] > 0"));
        });
        model.Entity<PartnerCreationRequest>(e => {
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
