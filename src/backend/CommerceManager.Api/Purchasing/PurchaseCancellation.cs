using System.Data;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using CommerceManager.Api.Data;
using CommerceManager.Api.Finance;
using CommerceManager.Api.Inventory;
using Microsoft.EntityFrameworkCore;
namespace CommerceManager.Api.Purchasing;

public sealed class PurchaseCancellation { public Guid Id { get; set; } = Guid.NewGuid(); public Guid CompanyId { get; set; } public Guid OrderId { get; set; } public Guid OperationId { get; set; } public string RequestHash { get; set; } = ""; public DateOnly EffectiveDate { get; set; } public string Reason { get; set; } = ""; public string CreatedBy { get; set; } = ""; public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow; }
public sealed record CancelPurchaseInput(Guid OperationId, DateOnly EffectiveDate, string Reason);
public static class PurchaseCancellationEndpoints
{
    public static void MapPurchaseCancellationEndpoints(this WebApplication app)
    {
        app.MapPost("/api/companies/{companyId:guid}/purchases/{id:guid}/cancel", async (Guid companyId, Guid id, CancelPurchaseInput input, ClaimsPrincipal user, AppDbContext db) =>
        {
            var uid = user.FindFirstValue(ClaimTypes.NameIdentifier)!; if (!await db.UserCompanies.AnyAsync(x => x.CompanyId == companyId && x.UserId == uid && (x.Role == "Owner" || x.Role == "Admin"))) return Results.NotFound();
            if (input.OperationId == Guid.Empty || input.EffectiveDate == default || input.EffectiveDate > DateOnly.FromDateTime(DateTime.UtcNow) || string.IsNullOrWhiteSpace(input.Reason) || input.Reason.Trim().Length > 470) return Results.ValidationProblem(new Dictionary<string, string[]> { ["purchase"] = ["Informe data e motivo válidos."] });
            var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(input))); await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted); await ReversalEndpoints.Lock(db, companyId);
            var previous = await db.Set<PurchaseCancellation>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.OperationId == input.OperationId); if (previous is not null) return previous.OrderId == id && previous.RequestHash == hash ? Results.Ok(new { previous.Id }) : Results.Conflict(new { title = "Operação já usada com outros dados." });
            var order = await db.Set<PurchaseOrder>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.Id == id); if (order is null) return Results.NotFound(); if (order.Status == "Cancelled" || input.EffectiveDate < order.OrderDate) return Results.Conflict(new { title = "Compra cancelada ou data anterior ao pedido." });
            if (await db.Set<GoodsReceipt>().AnyAsync(x => x.CompanyId == companyId && x.OrderId == id && !db.Set<ReceiptReversal>().Any(r => r.CompanyId == companyId && r.ReceiptId == x.Id && r.EffectiveDate <= input.EffectiveDate))) return Results.Conflict(new { title = "Estorne os recebimentos antes de cancelar a compra." });
            var link = await db.Set<PurchaseFinanceLink>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.OrderId == id); var payments = await db.Set<PurchasePayment>().Where(x => x.CompanyId == companyId && x.OrderId == id).ToListAsync(); var reversed = await db.Set<FinancialReversal>().Where(x => x.CompanyId == companyId && x.SourceType == "expenditure").ToListAsync();
            if (payments.Any(p => p.PaymentDate > input.EffectiveDate || !reversed.Any(r => r.SourceId == p.ExpenditureId && r.EffectiveDate <= input.EffectiveDate))) return Results.Conflict(new { title = "Estorne os pagamentos antes de cancelar a compra." });
            if (link?.ExpenditureId is Guid expenseId && link.CreatedForPurchase)
            {
                var expense = await db.Set<InitialExpenditure>().SingleAsync(x => x.CompanyId == companyId && x.Id == expenseId);
                var reimbursements = await db.Set<ReimbursementSettlement>().Where(x => x.CompanyId == companyId && x.ExpenditureId == expenseId).ToListAsync(); var reimbursementReversals = await db.Set<FinancialReversal>().Where(x => x.CompanyId == companyId && x.SourceType == "settlement").ToListAsync();
                if (input.EffectiveDate < expense.ExpenseDate || reimbursements.Any(p => p.PaymentDate > input.EffectiveDate || !reimbursementReversals.Any(r => r.SourceId == p.Id && r.EffectiveDate <= input.EffectiveDate))) return Results.Conflict(new { title = "Estorne os reembolsos antes de cancelar a compra." });
                var expenseReversal = reversed.SingleOrDefault(r => r.SourceId == expenseId); if (expenseReversal is not null && expenseReversal.EffectiveDate > input.EffectiveDate) return Results.Conflict(new { title = "A data antecede o estorno da obrigação." });
                if (expenseReversal is null) { if (await db.Set<FinancialReversal>().AnyAsync(r => r.CompanyId == companyId && r.OperationId == input.OperationId)) return Results.Conflict(new { title = "Identificador de estorno já utilizado." }); db.Add(new FinancialReversal { CompanyId = companyId, OperationId = input.OperationId, SourceType = "expenditure", SourceId = expenseId, Amount = expense.Amount, EffectiveDate = input.EffectiveDate, Reason = "Cancelamento de compra: " + input.Reason.Trim(), CreatedBy = uid }); }
            }
            if (link is not null) link.DetachedAt = DateTimeOffset.UtcNow;
            var cancellation = new PurchaseCancellation { CompanyId = companyId, OrderId = id, OperationId = input.OperationId, RequestHash = hash, EffectiveDate = input.EffectiveDate, Reason = input.Reason.Trim(), CreatedBy = uid }; db.Add(cancellation); order.Status = "Cancelled"; await db.SaveChangesAsync(); await tx.CommitAsync(); return Results.Created($"/api/companies/{companyId}/purchases/{id}", new { cancellation.Id });
        }).RequireAuthorization();
    }
}
