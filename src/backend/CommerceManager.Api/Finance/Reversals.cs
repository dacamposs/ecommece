using System.Data;
using System.Security.Claims;
using CommerceManager.Api.Data;
using CommerceManager.Api.Purchasing;
using Microsoft.EntityFrameworkCore;

namespace CommerceManager.Api.Finance;

public sealed class FinancialReversal
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public Guid OperationId { get; set; }
    public string SourceType { get; set; } = "";
    public Guid SourceId { get; set; }
    public Guid? ContributionSourceId { get; private set; }
    public Guid? ExpenditureSourceId { get; private set; }
    public Guid? SettlementSourceId { get; private set; }
    public decimal Amount { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public string Reason { get; set; } = "";
    public string CreatedBy { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
public sealed record ReversalInput(Guid OperationId, DateOnly EffectiveDate, string Reason);
public static class ReversalEndpoints
{
    public static async Task Lock(AppDbContext db, Guid companyId)
    {
        var resource = $"commerce-finance-{companyId:D}";
        await db.Database.ExecuteSqlInterpolatedAsync($"DECLARE @result int; EXEC @result = sp_getapplock @Resource={resource}, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000; IF @result < 0 THROW 51000, 'Não foi possível obter bloqueio financeiro.', 1;");
    }
    public static void MapReversalEndpoints(this WebApplication app)
    {
        var g = app.MapGroup("/api/companies/{companyId:guid}/financial-reversals").RequireAuthorization();
        g.MapGet("/", async (Guid companyId, ClaimsPrincipal user, AppDbContext db) =>
        {
            var uid = user.FindFirstValue(ClaimTypes.NameIdentifier)!;
            if (!await db.UserCompanies.AnyAsync(x => x.CompanyId == companyId && x.UserId == uid)) return Results.NotFound();
            return Results.Ok(await db.Set<FinancialReversal>().Where(x => x.CompanyId == companyId).OrderByDescending(x => x.CreatedAt).Select(x => new { x.Id, x.SourceType, x.SourceId, x.Amount, x.EffectiveDate, x.Reason, x.CreatedBy, x.CreatedAt }).ToListAsync());
        });
        g.MapPost("/{sourceType}/{sourceId:guid}", async (Guid companyId, string sourceType, Guid sourceId, ReversalInput input, ClaimsPrincipal user, AppDbContext db) =>
        {
            var uid = user.FindFirstValue(ClaimTypes.NameIdentifier)!;
            if (!await db.UserCompanies.AnyAsync(x => x.CompanyId == companyId && x.UserId == uid && (x.Role == "Owner" || x.Role == "Admin"))) return Results.NotFound();
            if (input.OperationId == Guid.Empty || input.EffectiveDate == default || string.IsNullOrWhiteSpace(input.Reason) || input.Reason.Trim().Length > 500 || (sourceType != "contribution" && sourceType != "expenditure" && sourceType != "settlement")) return Results.ValidationProblem(new Dictionary<string, string[]> { ["reversal"] = ["Informe tipo, data e motivo válidos."] });
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            await Lock(db, companyId);
            var existing = await db.Set<FinancialReversal>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.OperationId == input.OperationId);
            if (existing is not null) return existing.SourceType == sourceType && existing.SourceId == sourceId && existing.EffectiveDate == input.EffectiveDate && existing.Reason == input.Reason.Trim() ? Results.Ok(new { existing.Id }) : Results.Conflict(new { title = "Operação já usada com outros dados." });
            if (await db.Set<FinancialReversal>().AnyAsync(x => x.CompanyId == companyId && x.SourceType == sourceType && x.SourceId == sourceId)) return Results.Conflict(new { title = "Este lançamento já foi estornado." });
            decimal amount; DateOnly original;
            if (sourceType == "contribution")
            {
                var c = await db.Set<CapitalContribution>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.Id == sourceId);
                if (c is null) return Results.NotFound(); amount = c.Amount; original = c.EffectiveDate;
            }
            else if (sourceType == "expenditure")
            {
                var e = await db.Set<InitialExpenditure>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.Id == sourceId);
                if (e is null) return Results.NotFound(); amount = e.Amount; original = e.ExpenseDate;
                if (await db.Set<PurchaseFinanceLink>().AnyAsync(x => x.CompanyId == companyId && x.ExpenditureId == sourceId && x.PaymentSource == "Partner" && x.DetachedAt == null)) return Results.Conflict(new { title = "Cancele a compra vinculada para tratar esta obrigação." });
                if (await db.Set<ReimbursementSettlement>().AnyAsync(x => x.CompanyId == companyId && x.ExpenditureId == sourceId && (x.PaymentDate > input.EffectiveDate || db.Set<FinancialReversal>().Any(r => r.CompanyId == companyId && r.SourceType == "settlement" && r.SourceId == x.Id && r.EffectiveDate > input.EffectiveDate)))) return Results.Conflict(new { title = "A data deve ser posterior aos pagamentos e respectivos estornos." });
                if (await db.Set<ReimbursementSettlement>().AnyAsync(x => x.CompanyId == companyId && x.ExpenditureId == sourceId && !db.Set<FinancialReversal>().Any(r => r.CompanyId == companyId && r.SourceType == "settlement" && r.SourceId == x.Id))) return Results.Conflict(new { title = "Estorne os pagamentos antes de cancelar a aplicação." });
            }
            else
            {
                var s = await db.Set<ReimbursementSettlement>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.Id == sourceId);
                if (s is null) return Results.NotFound(); amount = s.Amount; original = s.PaymentDate;
                if (await db.Set<FinancialReversal>().AnyAsync(x => x.CompanyId == companyId && x.SourceType == "expenditure" && x.SourceId == s.ExpenditureId)) return Results.Conflict(new { title = "A aplicação foi cancelada." });
            }
            if (input.EffectiveDate > DateOnly.FromDateTime(DateTime.UtcNow)) return Results.ValidationProblem(new Dictionary<string, string[]> { ["reversal"] = ["A data de estorno não pode ser futura."] });
            if (input.EffectiveDate < original) return Results.ValidationProblem(new Dictionary<string, string[]> { ["reversal"] = ["A data não pode ser anterior ao lançamento original."] });
            var reversal = new FinancialReversal { CompanyId = companyId, SourceType = sourceType, SourceId = sourceId, OperationId = input.OperationId, Amount = amount, EffectiveDate = input.EffectiveDate, Reason = input.Reason.Trim(), CreatedBy = uid };
            db.Add(reversal); await db.SaveChangesAsync(); await tx.CommitAsync(); return Results.Created($"/api/companies/{companyId}/financial-reversals", new { reversal.Id });
        });
    }
}
