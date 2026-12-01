using System.Data;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using CommerceManager.Api.Data;
using CommerceManager.Api.Finance;
using CommerceManager.Api.Purchasing;
using Microsoft.EntityFrameworkCore;
namespace CommerceManager.Api.Inventory;

public sealed class ReceiptReversal { public Guid Id { get; set; } = Guid.NewGuid(); public Guid CompanyId { get; set; } public Guid ReceiptId { get; set; } public Guid OperationId { get; set; } public string RequestHash { get; set; } = ""; public DateOnly EffectiveDate { get; set; } public string Reason { get; set; } = ""; public string CreatedBy { get; set; } = ""; public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow; }
public sealed record ReverseReceiptInput(Guid OperationId, DateOnly EffectiveDate, string Reason);
public static class ReceiptReversalEndpoints
{
    public static void MapReceiptReversalEndpoints(this WebApplication app)
    {
        app.MapPost("/api/companies/{companyId:guid}/purchases/{orderId:guid}/receipts/{receiptId:guid}/reverse", async (Guid companyId, Guid orderId, Guid receiptId, ReverseReceiptInput input, ClaimsPrincipal user, AppDbContext db) =>
        {
            var uid = user.FindFirstValue(ClaimTypes.NameIdentifier)!; if (!await db.UserCompanies.AnyAsync(x => x.CompanyId == companyId && x.UserId == uid && (x.Role == "Owner" || x.Role == "Admin"))) return Results.NotFound();
            if (input.OperationId == Guid.Empty || input.EffectiveDate == default || input.EffectiveDate > DateOnly.FromDateTime(DateTime.UtcNow) || string.IsNullOrWhiteSpace(input.Reason) || input.Reason.Trim().Length > 500) return Results.ValidationProblem(new Dictionary<string, string[]> { ["receipt"] = ["Informe data e motivo válidos."] });
            var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(input))); await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted); await ReversalEndpoints.Lock(db, companyId);
            var previous = await db.Set<ReceiptReversal>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.OperationId == input.OperationId); if (previous is not null) return previous.ReceiptId == receiptId && previous.RequestHash == hash ? Results.Ok(new { previous.Id }) : Results.Conflict(new { title = "Operação já usada com outros dados." });
            var receipt = await db.Set<GoodsReceipt>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.Id == receiptId && x.OrderId == orderId); if (receipt is null) return Results.NotFound(); if (await db.Set<ReceiptReversal>().AnyAsync(x => x.CompanyId == companyId && x.ReceiptId == receiptId)) return Results.Conflict(new { title = "Recebimento já estornado." }); if (input.EffectiveDate < receipt.ReceivedAt) return Results.ValidationProblem(new Dictionary<string, string[]> { ["receipt"] = ["Data anterior ao recebimento."] });
            var lots = await db.Set<InventoryLot>().Where(x => x.CompanyId == companyId && x.ReceiptId == receiptId).ToListAsync(); var products = lots.Select(x => x.ProductId).Distinct().ToArray(); var allLotIds = await db.Set<InventoryLot>().Where(x => x.CompanyId == companyId && products.Contains(x.ProductId)).Select(x => x.Id).ToArrayAsync(); var moves = await db.Set<StockMovement>().Where(x => x.CompanyId == companyId && allLotIds.Contains(x.LotId)).ToListAsync(); if (moves.Any(x => x.EffectiveDate > input.EffectiveDate) || lots.Any(l => moves.Count(m => m.LotId == l.Id) != 1 || moves.Where(m => m.LotId == l.Id).Sum(m => m.Quantity) != l.QuantityReceived)) return Results.Conflict(new { title = "Lote já utilizado ou data anterior a outra movimentação; ajuste o estoque por procedimento apropriado." });
            var reversal = new ReceiptReversal { CompanyId = companyId, ReceiptId = receiptId, OperationId = input.OperationId, RequestHash = hash, EffectiveDate = input.EffectiveDate, Reason = input.Reason.Trim(), CreatedBy = uid }; db.Add(reversal); foreach (var lot in lots) db.Add(new StockMovement { CompanyId = companyId, LotId = lot.Id, Quantity = -lot.QuantityReceived, TotalCost = -lot.AcquisitionCost, EffectiveDate = input.EffectiveDate, MovementType = "ReceiptReversal", SourceId = reversal.Id, CreatedBy = uid });
            var order = await db.Set<PurchaseOrder>().SingleAsync(x => x.CompanyId == companyId && x.Id == orderId); var receiptIds = await db.Set<GoodsReceipt>().Where(x => x.CompanyId == companyId && x.OrderId == orderId && x.Id != receiptId).Select(x => x.Id).ToListAsync(); var alreadyReversed = await db.Set<ReceiptReversal>().Where(x => x.CompanyId == companyId && receiptIds.Contains(x.ReceiptId)).Select(x => x.ReceiptId).ToListAsync(); order.Status = receiptIds.Any(x => !alreadyReversed.Contains(x)) ? "PartiallyReceived" : "Confirmed"; await db.SaveChangesAsync(); await tx.CommitAsync(); return Results.Created($"/api/companies/{companyId}/purchases/{orderId}/receipts", new { reversal.Id });
        }).RequireAuthorization();
    }
}
