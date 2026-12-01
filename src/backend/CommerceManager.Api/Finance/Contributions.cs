using System.Security.Claims;
using CommerceManager.Api.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CommerceManager.Api.Finance;

public sealed class CapitalContribution
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public Guid PartnerId { get; set; }
    public Guid OperationId { get; set; }
    public decimal Amount { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public string Description { get; set; } = "";
    public string? Reference { get; set; }
    public string CreatedBy { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
public sealed class ContributionCashEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public Guid ContributionId { get; set; }
    public decimal Amount { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public string CreatedBy { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
public sealed record ContributionInput(Guid OperationId, Guid PartnerId, decimal Amount, DateOnly EffectiveDate, string Description, string? Reference);
public sealed record ContributionDto(Guid Id, Guid PartnerId, decimal Amount, DateOnly EffectiveDate, string Description, string? Reference, string CreatedBy, DateTimeOffset CreatedAt);

public static class ContributionEndpoints
{
    private static ContributionDto Dto(CapitalContribution c) => new(c.Id, c.PartnerId, c.Amount, c.EffectiveDate, c.Description, c.Reference, c.CreatedBy, c.CreatedAt);
    private static async Task<bool> Access(AppDbContext db, ClaimsPrincipal user, Guid company, bool write = false) => await db.UserCompanies.AnyAsync(x => x.CompanyId == company && x.UserId == user.FindFirstValue(ClaimTypes.NameIdentifier) && (!write || x.Role == "Owner" || x.Role == "Admin"));
    private static IResult Invalid(string message) => Results.ValidationProblem(new Dictionary<string, string[]> { ["contribution"] = [message] });
    private static IResult Existing(CapitalContribution c, ContributionInput x) => c.PartnerId == x.PartnerId && c.Amount == x.Amount && c.EffectiveDate == x.EffectiveDate && c.Description == x.Description.Trim() && c.Reference == (string.IsNullOrWhiteSpace(x.Reference) ? null : x.Reference.Trim()) ? Results.Ok(Dto(c)) : Results.Conflict(new { title = "Identificador de operação já usado com outros dados." });
    public static void MapContributionEndpoints(this WebApplication app)
    {
        var g = app.MapGroup("/api/companies/{companyId:guid}/contributions").RequireAuthorization();
        g.MapGet("/", async (Guid companyId, ClaimsPrincipal user, AppDbContext db) =>
        {
            if (!await Access(db, user, companyId)) return Results.NotFound();
            var list = await db.Set<CapitalContribution>().Where(x => x.CompanyId == companyId).OrderByDescending(x => x.EffectiveDate).ThenByDescending(x => x.CreatedAt).ToListAsync();
            return Results.Ok(list.Select(Dto));
        });
        g.MapGet("/summary", async (Guid companyId, DateOnly? asOf, ClaimsPrincipal user, AppDbContext db) =>
        {
            if (!await Access(db, user, companyId)) return Results.NotFound();
            var date = asOf ?? DateOnly.FromDateTime(DateTime.UtcNow);
            var contributions = await db.Set<CapitalContribution>().Where(x => x.CompanyId == companyId && x.EffectiveDate <= date).ToListAsync();
            var partners = await db.Set<BusinessPartner>().Where(x => x.CompanyId == companyId).Select(x => new { x.Id, x.Name }).ToListAsync();
            var reversals = await db.Set<FinancialReversal>().Where(x => x.CompanyId == companyId && x.SourceType == "contribution" && x.EffectiveDate <= date).ToListAsync();
            contributions = contributions.Where(x => !reversals.Any(r => r.SourceId == x.Id)).ToList();
            var total = contributions.Sum(x => x.Amount);
            var cash = await db.Set<ContributionCashEntry>().Where(x => x.CompanyId == companyId && x.EffectiveDate <= date).SumAsync(x => (decimal?)x.Amount) ?? 0m;
            return Results.Ok(new { asOf = date, totalCapital = total, cashFromContributions = cash - reversals.Sum(x => x.Amount), partners = partners.Select(p => { var amount = contributions.Where(x => x.PartnerId == p.Id).Sum(x => x.Amount); return new { partnerId = p.Id, p.Name, amount, percentage = total == 0 ? (decimal?)null : amount / total * 100m }; }) });
        });
        g.MapPost("/", async (Guid companyId, ContributionInput input, ClaimsPrincipal user, AppDbContext db) =>
        {
            if (!await Access(db, user, companyId, true)) return Results.NotFound();
            if (input.OperationId == Guid.Empty || input.PartnerId == Guid.Empty || !FinancialCalculations.IsValidAmount(input.Amount) || input.EffectiveDate == default || string.IsNullOrWhiteSpace(input.Description) || input.Description.Trim().Length > 500 || (input.Reference?.Trim().Length ?? 0) > 200) return Invalid("Confira o sócio, valor, data e descrição do aporte.");
            var existing = await db.Set<CapitalContribution>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.OperationId == input.OperationId);
            if (existing is not null) return Existing(existing, input);
            if (!await db.Set<BusinessPartner>().AnyAsync(x => x.CompanyId == companyId && x.Id == input.PartnerId && x.Active && x.JoinedAt <= input.EffectiveDate)) return Invalid("Sócio inválido, inativo ou com data de entrada posterior ao aporte.");
            var userId = user.FindFirstValue(ClaimTypes.NameIdentifier)!;
            var c = new CapitalContribution { CompanyId = companyId, PartnerId = input.PartnerId, OperationId = input.OperationId, Amount = input.Amount, EffectiveDate = input.EffectiveDate, Description = input.Description.Trim(), Reference = string.IsNullOrWhiteSpace(input.Reference) ? null : input.Reference.Trim(), CreatedBy = userId };
            db.Add(c); db.Add(new ContributionCashEntry { CompanyId = companyId, ContributionId = c.Id, Amount = c.Amount, EffectiveDate = c.EffectiveDate, CreatedBy = userId });
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
            {
                db.ChangeTracker.Clear();
                existing = await db.Set<CapitalContribution>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.OperationId == input.OperationId);
                if (existing is null) throw;
                return Existing(existing, input);
            }
            return Results.Created($"/api/companies/{companyId}/contributions/{c.Id}", Dto(c));
        });
        g.MapGet("/{id:guid}", async (Guid companyId, Guid id, ClaimsPrincipal user, AppDbContext db) =>
        {
            if (!await Access(db, user, companyId)) return Results.NotFound();
            var c = await db.Set<CapitalContribution>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.Id == id);
            return c is null ? Results.NotFound() : Results.Ok(Dto(c));
        });
    }
}
