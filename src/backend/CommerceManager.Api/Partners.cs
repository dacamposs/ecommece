using Microsoft.EntityFrameworkCore;
using CommerceManager.Api.Finance;
using System.Security.Cryptography;
using System.Text.Json;
using System.Data;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using CommerceManager.Api.Data;

namespace CommerceManager.Api;

public sealed class BusinessPartner
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public Company Company { get; set; } = null!;
    public string PersonType { get; set; } = "";
    public string Name { get; set; } = "";
    public string? DisplayName { get; set; }
    public string? TaxIdentifier { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public DateOnly JoinedAt { get; set; }
    public DateOnly? LeftAt { get; set; }
    public bool Active { get; set; } = true;
    public string? DeactivationReason { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
public sealed class PartnerDeactivation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public Guid PartnerId { get; set; }
    public DateOnly LeftAt { get; set; }
    public string? Reason { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string CreatedBy { get; set; } = "";
}
public sealed class PartnerCreationRequest
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public Guid OperationId { get; set; }
    public Guid PartnerId { get; set; }
    public string RequestHash { get; set; } = "";
}
public sealed record PartnerInput(string PersonType, string Name, string? DisplayName, string? TaxIdentifier, string? Email, string? Phone, DateOnly JoinedAt, string? Notes, Guid? OperationId = null, decimal InitialCapital = 0, DateOnly? CapitalEffectiveDate = null);
public sealed record DeactivateInput(DateOnly LeftAt, string? Reason);
public sealed record PartnerDto(Guid Id, string PersonType, string Name, string? DisplayName, string? TaxIdentifier, string? Email, string? Phone, DateOnly JoinedAt, DateOnly? LeftAt, bool Active, string? DeactivationReason, string? Notes, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public static class PartnerEndpoints
{
    static PartnerDto Dto(BusinessPartner p) => new(p.Id, p.PersonType, p.Name, p.DisplayName, p.TaxIdentifier, p.Email, p.Phone, p.JoinedAt, p.LeftAt, p.Active, p.DeactivationReason, p.Notes, p.CreatedAt, p.UpdatedAt);
    static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
    static string? Digits(string? s) => Clean(s) is null ? null : new string(s!.Where(char.IsAsciiDigit).ToArray());
    internal static bool ValidTax(string? raw, string type)
    {
        if (Clean(raw) is null) return true;
        if (raw!.Any(c => !char.IsAsciiDigit(c) && c != '.' && c != '-' && c != '/' && c != ' ')) return false;
        var s = Digits(raw)!; int n = type == "Individual" ? 11 : 14;
        if (s.Length != n || s.All(c => c == s[0])) return false;
        int[] w1 = n == 11 ? [10, 9, 8, 7, 6, 5, 4, 3, 2] : [5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];
        int[] w2 = n == 11 ? [11, 10, 9, 8, 7, 6, 5, 4, 3, 2] : [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];
        static int Check(string v, int[] w) { var r = w.Select((x, i) => x * (v[i] - '0')).Sum() % 11; return r < 2 ? 0 : 11 - r; }
        return Check(s, w1) == s[n - 2] - '0' && Check(s, w2) == s[n - 1] - '0';
    }
    static bool Valid(PartnerInput x) => (x.PersonType == "Individual" || x.PersonType == "Company") && !string.IsNullOrWhiteSpace(x.Name) && x.Name.Trim().Length <= 160 && (Clean(x.DisplayName)?.Length ?? 0) <= 160 && (Clean(x.Email)?.Length ?? 0) <= 256 && (Clean(x.Email) is null || new EmailAddressAttribute().IsValid(x.Email)) && (Clean(x.Phone)?.Length ?? 0) <= 40 && (Clean(x.Notes)?.Length ?? 0) <= 2000 && x.JoinedAt != default && ValidTax(x.TaxIdentifier, x.PersonType);
    static void Apply(BusinessPartner p, PartnerInput x) { p.PersonType = x.PersonType; p.Name = x.Name.Trim(); p.DisplayName = Clean(x.DisplayName); p.TaxIdentifier = Digits(x.TaxIdentifier); p.Email = Clean(x.Email); p.Phone = Clean(x.Phone); p.JoinedAt = x.JoinedAt; p.Notes = Clean(x.Notes); p.UpdatedAt = DateTimeOffset.UtcNow; }
    static async Task<bool> Access(AppDbContext db, ClaimsPrincipal user, Guid company, bool write = false) => await db.UserCompanies.AnyAsync(x => x.CompanyId == company && x.UserId == user.FindFirstValue(ClaimTypes.NameIdentifier) && (!write || x.Role == "Owner" || x.Role == "Admin"));
    static IResult Invalid(string message) => Results.ValidationProblem(new Dictionary<string, string[]> { ["partner"] = [message] });
    static async Task<bool> Duplicate(AppDbContext db, BusinessPartner p) => p.TaxIdentifier is not null && await db.Set<BusinessPartner>().AnyAsync(x => x.CompanyId == p.CompanyId && x.Id != p.Id && x.Active && x.TaxIdentifier == p.TaxIdentifier);
    public static void MapPartnerEndpoints(this WebApplication app)
    {
        var g = app.MapGroup("/api/companies/{companyId:guid}/partners").RequireAuthorization();
        g.MapGet("/", async (Guid companyId, bool? active, ClaimsPrincipal user, AppDbContext db) =>
        {
            if (!await Access(db, user, companyId)) return Results.NotFound();
            var items = await db.Set<BusinessPartner>().Where(x => x.CompanyId == companyId && (active == null || x.Active == active)).OrderBy(x => x.Name).ToListAsync();
            return Results.Ok(items.Select(Dto));
        });
        g.MapGet("/{id:guid}", async (Guid companyId, Guid id, ClaimsPrincipal user, AppDbContext db) =>
        {
            if (!await Access(db, user, companyId)) return Results.NotFound();
            var p = await db.Set<BusinessPartner>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.Id == id); return p is null ? Results.NotFound() : Results.Ok(Dto(p));
        });
        g.MapGet("/{id:guid}/deactivations", async (Guid companyId, Guid id, ClaimsPrincipal user, AppDbContext db) =>
        {
            if (!await Access(db, user, companyId)) return Results.NotFound();
            if (!await db.Set<BusinessPartner>().AnyAsync(x => x.CompanyId == companyId && x.Id == id)) return Results.NotFound();
            var events = await db.Set<PartnerDeactivation>().Where(x => x.CompanyId == companyId && x.PartnerId == id).OrderBy(x => x.CreatedAt).Select(x => new { x.Id, x.LeftAt, x.Reason, x.CreatedAt, x.CreatedBy }).ToListAsync();
            return Results.Ok(events);
        });
        g.MapPost("/", async (Guid companyId, PartnerInput input, ClaimsPrincipal user, AppDbContext db) =>
        {
            if (!await Access(db, user, companyId, true)) return Results.NotFound();
            if (!Valid(input) || input.InitialCapital < 0 || (input.InitialCapital > 0 && (!FinancialCalculations.IsValidAmount(input.InitialCapital) || input.OperationId is null || input.OperationId == Guid.Empty || input.CapitalEffectiveDate is null || input.CapitalEffectiveDate < input.JoinedAt)) || (input.OperationId.HasValue && input.OperationId == Guid.Empty)) return Invalid("Confira os dados do sócio e do capital inicial.");
            var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(input)));
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            await ReversalEndpoints.Lock(db, companyId);
            if (input.OperationId.HasValue)
            {
                var request = await db.Set<PartnerCreationRequest>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.OperationId == input.OperationId.Value);
                if (request is not null)
                {
                    if (request.RequestHash != hash) return Results.Conflict(new { title = "Operação já usada com outros dados." });
                    var original = await db.Set<BusinessPartner>().SingleAsync(x => x.CompanyId == companyId && x.Id == request.PartnerId);
                    return Results.Ok(Dto(original));
                }
            }
            var p = new BusinessPartner { CompanyId = companyId }; Apply(p, input);
            if (await Duplicate(db, p)) return Invalid("Já existe sócio ativo com este CPF/CNPJ nesta empresa.");
            db.Add(p);
            if (input.OperationId.HasValue) db.Add(new PartnerCreationRequest { CompanyId = companyId, OperationId = input.OperationId.Value, PartnerId = p.Id, RequestHash = hash });
            if (input.InitialCapital > 0)
            {
                var uid = user.FindFirstValue(ClaimTypes.NameIdentifier)!;
                var c = new CapitalContribution { CompanyId = companyId, PartnerId = p.Id, OperationId = input.OperationId!.Value, Amount = input.InitialCapital, EffectiveDate = input.CapitalEffectiveDate!.Value, Description = "Capital inicial integralizado", CreatedBy = uid };
                db.Add(c); db.Add(new ContributionCashEntry { CompanyId = companyId, ContributionId = c.Id, Amount = c.Amount, EffectiveDate = c.EffectiveDate, CreatedBy = uid });
            }
            try { await db.SaveChangesAsync(); await tx.CommitAsync(); } catch (DbUpdateException) { return Invalid("Não foi possível salvar o sócio; confira os dados informados."); }
            return Results.Created($"/api/companies/{companyId}/partners/{p.Id}", Dto(p));
        });
        g.MapPut("/{id:guid}", async (Guid companyId, Guid id, PartnerInput input, ClaimsPrincipal user, AppDbContext db) =>
        {
            if (!await Access(db, user, companyId, true)) return Results.NotFound();
            var p = await db.Set<BusinessPartner>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.Id == id); if (p is null) return Results.NotFound();
            if (!Valid(input) || (p.LeftAt is not null && input.JoinedAt > p.LeftAt)) return Invalid("Confira os dados e as datas do sócio.");
            Apply(p, input); if (p.Active && await Duplicate(db, p)) return Invalid("Já existe sócio ativo com este CPF/CNPJ nesta empresa.");
            try { await db.SaveChangesAsync(); } catch (DbUpdateException) { return Invalid("Não foi possível salvar o sócio; confira os dados informados."); }
            return Results.NoContent();
        });
        g.MapPatch("/{id:guid}/deactivate", async (Guid companyId, Guid id, DeactivateInput input, ClaimsPrincipal user, AppDbContext db) =>
        {
            if (!await Access(db, user, companyId, true)) return Results.NotFound();
            var p = await db.Set<BusinessPartner>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.Id == id); if (p is null) return Results.NotFound();
            if (!p.Active || input.LeftAt == default || input.LeftAt < p.JoinedAt || (Clean(input.Reason)?.Length ?? 0) > 500) return Invalid("Confira a situação, a data de saída e o motivo.");
            p.Active = false; p.LeftAt = input.LeftAt; p.DeactivationReason = Clean(input.Reason); p.UpdatedAt = DateTimeOffset.UtcNow; db.Add(new PartnerDeactivation { CompanyId = companyId, PartnerId = id, LeftAt = input.LeftAt, Reason = Clean(input.Reason), CreatedBy = user.FindFirstValue(ClaimTypes.NameIdentifier)! }); await db.SaveChangesAsync(); return Results.NoContent();
        });
        g.MapPatch("/{id:guid}/reactivate", async (Guid companyId, Guid id, ClaimsPrincipal user, AppDbContext db) =>
        {
            if (!await Access(db, user, companyId, true)) return Results.NotFound();
            var p = await db.Set<BusinessPartner>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.Id == id); if (p is null) return Results.NotFound();
            if (p.Active) return Invalid("O sócio já está ativo."); if (await Duplicate(db, p)) return Invalid("Já existe sócio ativo com este CPF/CNPJ nesta empresa.");
            p.Active = true; p.LeftAt = null; p.DeactivationReason = null; p.UpdatedAt = DateTimeOffset.UtcNow; try { await db.SaveChangesAsync(); } catch (DbUpdateException) { return Invalid("Não foi possível reativar o sócio."); }
            return Results.NoContent();
        });
    }
}
