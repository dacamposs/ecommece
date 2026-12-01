using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using CommerceManager.Api.Catalog;
using CommerceManager.Api.Data;
using CommerceManager.Api.Finance;
using Microsoft.EntityFrameworkCore;
using System.Data;
namespace CommerceManager.Api.Purchasing;

public sealed class PurchaseOrder
{
    public Guid Id { get; set; } = Guid.NewGuid(); public Guid CompanyId { get; set; }
    public Guid SupplierId { get; set; }
    public Guid OperationId { get; set; }
    public string RequestHash { get; set; } = ""; public DateOnly OrderDate { get; set; }
    public string? Reference { get; set; }
    public string? Notes { get; set; }
    public decimal AdditionalCosts { get; set; }
    public decimal Total { get; set; }
    public string Status { get; set; } = "Draft"; public string CreatedBy { get; set; } = ""; public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
public sealed class PurchaseOrderLine
{
    public Guid Id { get; set; } = Guid.NewGuid(); public Guid CompanyId { get; set; }
    public Guid OrderId { get; set; }
    public Guid ProductId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Discount { get; set; }
    public decimal AllocatedCost { get; set; }
    public decimal TotalCost { get; set; }
}
public sealed record PurchaseLineInput(Guid ProductId, decimal Quantity, decimal UnitPrice, decimal Discount);
public sealed record PurchaseDraftInput(Guid OperationId, Guid SupplierId, DateOnly OrderDate, string? Reference, string? Notes, decimal AdditionalCosts, PurchaseLineInput[] Lines);
public static class PurchaseEndpoints
{
    static async Task<bool> Access(AppDbContext db, ClaimsPrincipal user, Guid company, bool write = false) => await db.UserCompanies.AnyAsync(x => x.CompanyId == company && x.UserId == user.FindFirstValue(ClaimTypes.NameIdentifier) && (!write || x.Role == "Owner" || x.Role == "Admin"));
    static IResult Invalid(string message) => Results.ValidationProblem(new Dictionary<string, string[]> { ["purchase"] = [message] });
    static object Dto(PurchaseOrder p, IEnumerable<PurchaseOrderLine> lines) => new { p.Id, p.SupplierId, p.OrderDate, p.Reference, p.Notes, p.AdditionalCosts, p.Total, p.Status, p.CreatedAt, p.CreatedBy, lines = lines.Select(x => new { x.Id, x.ProductId, x.Quantity, x.UnitPrice, x.Discount, x.AllocatedCost, x.TotalCost }) };
    public static void MapPurchaseEndpoints(this WebApplication app)
    {
        var g = app.MapGroup("/api/companies/{companyId:guid}/purchases").RequireAuthorization();
        g.MapGet("/", async (Guid companyId, ClaimsPrincipal user, AppDbContext db) => { if (!await Access(db, user, companyId)) return Results.NotFound(); return Results.Ok(await db.Set<PurchaseOrder>().Where(x => x.CompanyId == companyId).OrderByDescending(x => x.OrderDate).Select(x => new { x.Id, x.SupplierId, x.OrderDate, x.Reference, x.Total, x.Status, x.CreatedAt }).ToListAsync()); });
        g.MapGet("/{id:guid}", async (Guid companyId, Guid id, ClaimsPrincipal user, AppDbContext db) => { if (!await Access(db, user, companyId)) return Results.NotFound(); var p = await db.Set<PurchaseOrder>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.Id == id); if (p is null) return Results.NotFound(); var lines = await db.Set<PurchaseOrderLine>().Where(x => x.CompanyId == companyId && x.OrderId == id).ToListAsync(); return Results.Ok(Dto(p, lines)); });
        g.MapPost("/", async (Guid companyId, PurchaseDraftInput input, ClaimsPrincipal user, AppDbContext db) =>
        {
            if (!await Access(db, user, companyId, true)) return Results.NotFound();
            if (input.OperationId == Guid.Empty || input.SupplierId == Guid.Empty || input.OrderDate == default || input.Lines is null || input.Lines.Length is < 1 or > 100 || (input.Reference?.Trim().Length ?? 0) > 200 || (input.Notes?.Trim().Length ?? 0) > 2000 || input.Lines.Any(x => x is null) || input.Lines.Select(x => x.ProductId).Distinct().Count() != input.Lines.Length) return Invalid("Confira os dados e itens da compra.");
            if (input.Lines.Any(x => x.Quantity > 999999999999.9999m || x.UnitPrice > 999999999999.99m || x.Discount > 999999999999.99m)) return Invalid("Valores excedem os limites permitidos.");
            var hash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(input)));
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted); await ReversalEndpoints.Lock(db, companyId);
            var existing = await db.Set<PurchaseOrder>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.OperationId == input.OperationId);
            if (existing is not null) { if (existing.RequestHash != hash) return Results.Conflict(new { title = "Operação já usada com outros dados." }); var previous = await db.Set<PurchaseOrderLine>().Where(x => x.CompanyId == companyId && x.OrderId == existing.Id).ToListAsync(); return Results.Ok(Dto(existing, previous)); }
            if (!await db.Set<Supplier>().AnyAsync(x => x.CompanyId == companyId && x.Id == input.SupplierId && x.Active)) return Invalid("Fornecedor inválido.");
            var ids = input.Lines.Select(x => x.ProductId).ToArray(); if (await db.Set<Product>().CountAsync(x => x.CompanyId == companyId && x.Active && ids.Contains(x.Id)) != ids.Length) return Invalid("Há produtos inválidos ou inativos.");
            IReadOnlyList<AllocatedAcquisition> allocated; try { allocated = AcquisitionCostAllocation.Calculate(input.Lines.Select(x => new AcquisitionLine(x.ProductId, x.Quantity, x.UnitPrice, x.Discount)), input.AdditionalCosts); } catch (Exception ex) when (ex is ArgumentException or OverflowException) { return Invalid("Confira quantidades, valores, descontos e custos adicionais."); }
            if (allocated.Any(x => x.TotalCost > 9999999999999999.99m) || allocated.Sum(x => x.TotalCost) > 9999999999999999.99m) return Invalid("Valor total excede o limite permitido.");
            var order = new PurchaseOrder { CompanyId = companyId, SupplierId = input.SupplierId, OperationId = input.OperationId, RequestHash = hash, OrderDate = input.OrderDate, Reference = string.IsNullOrWhiteSpace(input.Reference) ? null : input.Reference.Trim(), Notes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim(), AdditionalCosts = input.AdditionalCosts, Total = allocated.Sum(x => x.TotalCost), CreatedBy = user.FindFirstValue(ClaimTypes.NameIdentifier)! };
            var lines = input.Lines.Select(x => new PurchaseOrderLine { CompanyId = companyId, OrderId = order.Id, ProductId = x.ProductId, Quantity = x.Quantity, UnitPrice = x.UnitPrice, Discount = x.Discount, AllocatedCost = allocated.Single(y => y.Id == x.ProductId).AllocatedCost, TotalCost = allocated.Single(y => y.Id == x.ProductId).TotalCost }).ToArray(); db.Add(order); db.AddRange(lines); await db.SaveChangesAsync(); await tx.CommitAsync(); return Results.Created($"/api/companies/{companyId}/purchases/{order.Id}", Dto(order, lines));
        });
    }
}
