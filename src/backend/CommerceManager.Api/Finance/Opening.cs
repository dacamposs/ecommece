using System.Data;
using System.Security.Claims;
using CommerceManager.Api.Data;
using Microsoft.EntityFrameworkCore;
namespace CommerceManager.Api.Finance;

public sealed class OpeningBalance
{
    public Guid Id { get; set; } = Guid.NewGuid(); public Guid CompanyId { get; set; }
    public Guid OperationId { get; set; }
    public decimal Amount { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public string Reason { get; set; } = ""; public string CreatedBy { get; set; } = ""; public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
public sealed record OpeningInput(Guid OperationId, decimal Amount, DateOnly EffectiveDate, string Reason);
public static class OpeningEndpoints
{
    public static void MapOpeningEndpoints(this WebApplication app)
    {
        app.MapPost("/api/companies/{companyId:guid}/opening-balance", async (Guid companyId, OpeningInput input, ClaimsPrincipal user, AppDbContext db) =>
        {
            var uid = user.FindFirstValue(ClaimTypes.NameIdentifier)!;
            if (!await db.UserCompanies.AnyAsync(x => x.CompanyId == companyId && x.UserId == uid && (x.Role == "Owner" || x.Role == "Admin"))) return Results.NotFound();
            if (input.OperationId == Guid.Empty || !FinancialCalculations.IsValidAmount(input.Amount) || input.EffectiveDate == default || input.EffectiveDate > DateOnly.FromDateTime(DateTime.UtcNow) || string.IsNullOrWhiteSpace(input.Reason) || input.Reason.Trim().Length > 500) return Results.ValidationProblem(new Dictionary<string, string[]> { ["opening"] = ["Informe valor, data e motivo válidos."] });
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted); await ReversalEndpoints.Lock(db, companyId);
            var existing = await db.Set<OpeningBalance>().SingleOrDefaultAsync(x => x.CompanyId == companyId);
            if (existing is not null) return existing.OperationId == input.OperationId && existing.Amount == input.Amount && existing.EffectiveDate == input.EffectiveDate && existing.Reason == input.Reason.Trim() ? Results.Ok(new { existing.Id }) : Results.Conflict(new { title = "Já existe ajuste de abertura nesta empresa." });
            var opening = new OpeningBalance { CompanyId = companyId, OperationId = input.OperationId, Amount = input.Amount, EffectiveDate = input.EffectiveDate, Reason = input.Reason.Trim(), CreatedBy = uid }; db.Add(opening); await db.SaveChangesAsync(); await tx.CommitAsync(); return Results.Created($"/api/companies/{companyId}/opening-balance", new { opening.Id });
        }).RequireAuthorization();
    }
}
