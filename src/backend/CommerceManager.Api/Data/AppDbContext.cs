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
