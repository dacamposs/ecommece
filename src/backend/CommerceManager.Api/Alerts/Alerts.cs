using System.Data;
using System.Security.Claims;
using CommerceManager.Api.Catalog;
using CommerceManager.Api.Data;
using CommerceManager.Api.Finance;
using CommerceManager.Api.Inventory;
using CommerceManager.Api.Pricing;
using CommerceManager.Api.Purchasing;
using Microsoft.EntityFrameworkCore;
namespace CommerceManager.Api.Alerts;

public sealed class AlertEvent { public Guid Id { get; set; } = Guid.NewGuid(); public Guid CompanyId { get; set; } public Guid ProductId { get; set; } public Guid SubjectId { get; set; } public string Kind { get; set; } = ""; public string Message { get; set; } = ""; public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow; public DateTimeOffset? AcknowledgedAt { get; set; } public string? AcknowledgedBy { get; set; } public DateTimeOffset? ResolvedAt { get; set; } }
public static class AlertEndpoints
{
    static async Task<bool> Access(AppDbContext db, ClaimsPrincipal user, Guid company, bool write = false) => await db.UserCompanies.AnyAsync(x => x.CompanyId == company && x.UserId == user.FindFirstValue(ClaimTypes.NameIdentifier) && (!write || x.Role == "Owner" || x.Role == "Admin"));
    public static void MapAlertEndpoints(this WebApplication app)
    {
        var g = app.MapGroup("/api/companies/{companyId:guid}/alerts").RequireAuthorization();
        g.MapGet("/", async (Guid companyId, ClaimsPrincipal user, AppDbContext db) => { if (!await Access(db, user, companyId)) return Results.NotFound(); return Results.Ok(await db.Set<AlertEvent>().Where(x => x.CompanyId == companyId).OrderByDescending(x => x.CreatedAt).Select(x => new { x.Id, x.ProductId, x.SubjectId, x.Kind, x.Message, x.CreatedAt, x.AcknowledgedAt, x.AcknowledgedBy, x.ResolvedAt }).ToListAsync()); });
        g.MapPost("/refresh", async (Guid companyId, ClaimsPrincipal user, AppDbContext db) =>
        {
            if (!await Access(db, user, companyId, true)) return Results.NotFound(); await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted); await ReversalEndpoints.Lock(db, companyId); var today = DateOnly.FromDateTime(DateTime.UtcNow); var products = await db.Set<Product>().Where(x => x.CompanyId == companyId && x.Active).ToListAsync(); var policies = await db.Set<PricingPolicy>().Where(x => x.CompanyId == companyId).ToListAsync(); var lots = await db.Set<InventoryLot>().Where(x => x.CompanyId == companyId && x.ReceivedAt <= today).ToListAsync(); var moves = await db.Set<StockMovement>().Where(x => x.CompanyId == companyId && x.EffectiveDate <= today).ToListAsync(); var reversedReceipts = await db.Set<ReceiptReversal>().Where(x => x.CompanyId == companyId && x.EffectiveDate <= today).Select(x => x.ReceiptId).ToListAsync(); var purchaseLines = await db.Set<PurchaseOrderLine>().Where(x => x.CompanyId == companyId).ToListAsync(); var open = await db.Set<AlertEvent>().Where(x => x.CompanyId == companyId && x.ResolvedAt == null).ToListAsync(); var desired = new List<(Guid Product, Guid Subject, string Kind, string Message)>();
            foreach (var product in products)
            {
                var policy = policies.SingleOrDefault(x => x.ProductId == product.Id); var owned = lots.Where(x => x.ProductId == product.Id).ToList(); var usable = owned.Where(x => !x.ExpiresAt.HasValue || x.ExpiresAt >= today).ToList(); var qty = usable.Sum(l => moves.Where(m => m.LotId == l.Id).Sum(m => m.Quantity)); var cost = usable.Sum(l => moves.Where(m => m.LotId == l.Id).Sum(m => m.TotalCost)); if (product.MinimumStock > 0 && qty < product.MinimumStock) desired.Add((product.Id, product.Id, "LowStock", $"Estoque disponível {qty}; sugestão de reposição {Math.Max(0, product.DesiredStock - qty)} {product.Unit}."));
                foreach (var lot in owned.Where(l => l.ExpiresAt.HasValue && moves.Where(m => m.LotId == l.Id).Sum(m => m.Quantity) > 0)) { if (lot.ExpiresAt < today) desired.Add((product.Id, lot.Id, "Expired", $"Lote {lot.Batch} vencido em {lot.ExpiresAt:dd/MM/yyyy}.")); else if (policy is not null && policy.ExpiryAlertDays > 0 && lot.ExpiresAt.GetValueOrDefault().DayNumber - today.DayNumber <= policy.ExpiryAlertDays) desired.Add((product.Id, lot.Id, "Expiring", $"Lote {lot.Batch} vence em {lot.ExpiresAt:dd/MM/yyyy}.")); }
                var purchaseLots = owned.Where(x => x.OrderLineId.HasValue && (!x.ReceiptId.HasValue || !reversedReceipts.Contains(x.ReceiptId.Value))).OrderByDescending(x => x.ReceivedAt).ThenByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).GroupBy(x => x.OrderLineId!.Value).Select(x => x.First()).Take(2).ToList(); if (policy is not null && policy.CostIncreasePercent > 0 && purchaseLots.Count == 2) { var currentLine = purchaseLines.Single(x => x.Id == purchaseLots[0].OrderLineId); var priorLine = purchaseLines.Single(x => x.Id == purchaseLots[1].OrderLineId); var current = currentLine.TotalCost / currentLine.Quantity; var prior = priorLine.TotalCost / priorLine.Quantity; if (prior > 0 && (current - prior) / prior * 100m >= policy.CostIncreasePercent) desired.Add((product.Id, product.Id, "CostIncrease", $"Custo de reposição subiu {(current - prior) / prior * 100m:F2}%.")); }
                if (policy is not null && policy.MinimumMargin > 0 && qty > 0) { var margin = PricingMath.Margin(product.Price, cost / qty, policy.FeePercent, policy.TaxPercent); if (margin.HasValue && margin < policy.MinimumMargin) desired.Add((product.Id, product.Id, "LowMargin", $"Margem estimada {margin:F2}% abaixo da margem mínima.")); }
            }
            var now = DateTimeOffset.UtcNow; foreach (var e in open) { var item = desired.FirstOrDefault(x => x.Product == e.ProductId && x.Subject == e.SubjectId && x.Kind == e.Kind); if (item == default) e.ResolvedAt = now; else e.Message = item.Message; }
            foreach (var item in desired) if (!open.Any(x => x.ProductId == item.Product && x.SubjectId == item.Subject && x.Kind == item.Kind)) db.Add(new AlertEvent { CompanyId = companyId, ProductId = item.Product, SubjectId = item.Subject, Kind = item.Kind, Message = item.Message });
            await db.SaveChangesAsync(); await tx.CommitAsync(); return Results.NoContent();
        });
        g.MapPatch("/{id:guid}/acknowledge", async (Guid companyId, Guid id, ClaimsPrincipal user, AppDbContext db) => { if (!await Access(db, user, companyId, true)) return Results.NotFound(); var item = await db.Set<AlertEvent>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.Id == id); if (item is null) return Results.NotFound(); if (item.AcknowledgedAt is null) { item.AcknowledgedAt = DateTimeOffset.UtcNow; item.AcknowledgedBy = user.FindFirstValue(ClaimTypes.NameIdentifier)!; await db.SaveChangesAsync(); } return Results.NoContent(); });
    }
}
