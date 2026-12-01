using System.Data;
using System.Security.Claims;
using CommerceManager.Api.Data;
using CommerceManager.Api.Finance;
using Microsoft.EntityFrameworkCore;
namespace CommerceManager.Api.Purchasing;

public sealed class PurchaseFinanceLink
{
    public Guid Id { get; set; } = Guid.NewGuid(); public Guid CompanyId { get; set; }
    public Guid OrderId { get; set; }
    public Guid? ExpenditureId { get; set; }
    public bool CreatedForPurchase { get; set; }
    public DateTimeOffset? DetachedAt { get; set; }
    public string PaymentSource { get; set; } = ""; public Guid OperationId { get; set; }
    public string RequestHash { get; set; } = ""; public string CreatedBy { get; set; } = ""; public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
public sealed class PurchasePayment
{
    public Guid Id { get; set; } = Guid.NewGuid(); public Guid CompanyId { get; set; }
    public Guid OrderId { get; set; }
    public Guid ExpenditureId { get; set; }
    public Guid? InstallmentId { get; set; }
    public Guid? RequestedInstallmentId { get; set; }
    public Guid OperationId { get; set; }
    public decimal Amount { get; set; }
    public DateOnly PaymentDate { get; set; }
    public string CreatedBy { get; set; } = ""; public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
public sealed class PurchaseInstallment { public Guid Id { get; set; } = Guid.NewGuid(); public Guid CompanyId { get; set; } public Guid OrderId { get; set; } public int Sequence { get; set; } public decimal Amount { get; set; } public DateOnly DueDate { get; set; } }
public sealed record PurchaseInstallmentInput(decimal Amount, DateOnly DueDate);
public sealed record ConfirmPurchaseInput(Guid OperationId, string PaymentSource, Guid? PartnerId, Guid? ExistingExpenditureId, PurchaseInstallmentInput[]? Installments = null);
public sealed record PurchasePaymentInput(Guid OperationId, decimal Amount, DateOnly PaymentDate, Guid? InstallmentId = null);
public static class PurchaseFinanceEndpoints
{
    static async Task<bool> Access(AppDbContext db, ClaimsPrincipal user, Guid company, bool write = false) => await db.UserCompanies.AnyAsync(x => x.CompanyId == company && x.UserId == user.FindFirstValue(ClaimTypes.NameIdentifier) && (!write || x.Role == "Owner" || x.Role == "Admin"));
    static IResult Invalid(string message) => Results.ValidationProblem(new Dictionary<string, string[]> { ["purchase"] = [message] });
    public static void MapPurchaseFinanceEndpoints(this WebApplication app)
    {
        var g = app.MapGroup("/api/companies/{companyId:guid}/purchases").RequireAuthorization();
        g.MapGet("/{id:guid}/finance", async (Guid companyId, Guid id, ClaimsPrincipal user, AppDbContext db) =>
        {
            if (!await Access(db, user, companyId)) return Results.NotFound(); var order = await db.Set<PurchaseOrder>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.Id == id); if (order is null) return Results.NotFound(); var link = await db.Set<PurchaseFinanceLink>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.OrderId == id); if (link is null) return Results.Ok(new { confirmed = false, total = order.Total, paid = 0m, pending = 0m, paymentSource = (string?)null, expenditureId = (Guid?)null });
            var today = DateOnly.FromDateTime(DateTime.UtcNow); var reversed = await db.Set<FinancialReversal>().Where(x => x.CompanyId == companyId && x.EffectiveDate <= today).ToListAsync(); decimal paid = 0m;
            if (link.PaymentSource == "Company") { var payments = await db.Set<PurchasePayment>().Where(x => x.CompanyId == companyId && x.OrderId == id && x.PaymentDate <= today).ToListAsync(); paid = payments.Where(x => !reversed.Any(r => r.SourceType == "expenditure" && r.SourceId == x.ExpenditureId)).Sum(x => x.Amount); if (link.ExpenditureId.HasValue && !reversed.Any(r => r.SourceType == "expenditure" && r.SourceId == link.ExpenditureId.Value)) { var expense = await db.Set<InitialExpenditure>().SingleAsync(x => x.CompanyId == companyId && x.Id == link.ExpenditureId.Value); if (expense.ExpenseDate <= today) paid += order.Total; } }
            else if (link.ExpenditureId.HasValue) { var payments = await db.Set<ReimbursementSettlement>().Where(x => x.CompanyId == companyId && x.ExpenditureId == link.ExpenditureId.Value && x.PaymentDate <= today).ToListAsync(); paid = payments.Where(x => !reversed.Any(r => r.SourceType == "settlement" && r.SourceId == x.Id)).Sum(x => x.Amount); }
            return Results.Ok(new { confirmed = true, total = order.Total, paid, pending = order.Status == "Cancelled" ? 0m : order.Total - paid, paymentSource = link.PaymentSource, expenditureId = link.ExpenditureId });
        });
        g.MapGet("/{id:guid}/installments", async (Guid companyId, Guid id, ClaimsPrincipal user, AppDbContext db) =>
        {
            if (!await Access(db, user, companyId)) return Results.NotFound(); var order = await db.Set<PurchaseOrder>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.Id == id); if (order is null) return Results.NotFound(); var link = await db.Set<PurchaseFinanceLink>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.OrderId == id); var installments = await db.Set<PurchaseInstallment>().Where(x => x.CompanyId == companyId && x.OrderId == id).OrderBy(x => x.Sequence).ToListAsync(); var payments = await db.Set<PurchasePayment>().Where(x => x.CompanyId == companyId && x.OrderId == id).ToListAsync(); var reversed = await db.Set<FinancialReversal>().Where(x => x.CompanyId == companyId && x.SourceType == "expenditure").ToListAsync(); var linkedPaid = link?.ExpenditureId is Guid linkedId && !reversed.Any(x => x.SourceId == linkedId); return Results.Ok(installments.Select(x => { var paid = linkedPaid ? x.Amount : payments.Where(p => p.InstallmentId == x.Id && !reversed.Any(r => r.SourceId == p.ExpenditureId)).Sum(p => p.Amount); return new { x.Id, x.Sequence, x.Amount, x.DueDate, paid, pending = order.Status == "Cancelled" ? 0m : x.Amount - paid }; }));
        });
        g.MapPost("/{id:guid}/confirm", async (Guid companyId, Guid id, ConfirmPurchaseInput input, ClaimsPrincipal user, AppDbContext db) =>
        {
            if (!await Access(db, user, companyId, true)) return Results.NotFound(); if (input.OperationId == Guid.Empty || (input.PaymentSource != "Company" && input.PaymentSource != "Partner") || (input.PaymentSource == "Partner") != input.PartnerId.HasValue) return Invalid("Confira a origem de pagamento e o sócio.");
            var hash = System.Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(input)));
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted); await ReversalEndpoints.Lock(db, companyId);
            var order = await db.Set<PurchaseOrder>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.Id == id); if (order is null) return Results.NotFound();
            var existing = await db.Set<PurchaseFinanceLink>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.OperationId == input.OperationId); if (existing is not null) return existing.OrderId == id && existing.RequestHash == hash ? Results.Ok(new { existing.Id }) : Results.Conflict(new { title = "Operação já usada com outros dados." });
            if (order.Status != "Draft") return Results.Conflict(new { title = "Compra já foi confirmada ou cancelada." }); if (order.Total <= 0) return Invalid("O valor da compra deve ser positivo para confirmação.");
            var installments = input.Installments;
            if (input.PaymentSource == "Partner" && installments is { Length: > 0 }) return Invalid("Parcelas são aplicáveis a pagamentos pela empresa.");
            if (input.PaymentSource == "Company") { if (installments is null || installments.Length == 0) installments = [new PurchaseInstallmentInput(order.Total, order.OrderDate)]; if (installments.Length > 100 || installments.Any(x => x is null || !FinancialCalculations.IsValidAmount(x.Amount) || x.DueDate < order.OrderDate) || installments.Sum(x => x.Amount) != order.Total) return Invalid("Confira valores e vencimentos das parcelas."); }
            InitialExpenditure? expenditure = null;
            if (input.ExistingExpenditureId.HasValue) { expenditure = await db.Set<InitialExpenditure>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.Id == input.ExistingExpenditureId.Value); if (expenditure is null || expenditure.Amount != order.Total || expenditure.ExpenseDate > DateOnly.FromDateTime(DateTime.UtcNow) || expenditure.PaymentSource != input.PaymentSource || expenditure.PartnerId != input.PartnerId || await db.Set<FinancialReversal>().AnyAsync(x => x.CompanyId == companyId && x.SourceType == "expenditure" && x.SourceId == input.ExistingExpenditureId.Value) || await db.Set<PurchaseFinanceLink>().AnyAsync(x => x.CompanyId == companyId && x.ExpenditureId == input.ExistingExpenditureId.Value && x.DetachedAt == null) || await db.Set<PurchasePayment>().AnyAsync(x => x.CompanyId == companyId && x.ExpenditureId == input.ExistingExpenditureId.Value)) return Invalid("Lançamento financeiro incompatível ou já vinculado."); }
            else if (input.PaymentSource == "Partner") { if (order.OrderDate > DateOnly.FromDateTime(DateTime.UtcNow)) return Invalid("Compra paga pelo sócio não pode ter data futura."); if (!await db.Set<CommerceManager.Api.BusinessPartner>().AnyAsync(x => x.CompanyId == companyId && x.Id == input.PartnerId && x.Active && x.JoinedAt <= order.OrderDate)) return Invalid("Sócio inválido."); expenditure = new InitialExpenditure { CompanyId = companyId, OperationId = input.OperationId, PartnerId = input.PartnerId, Amount = order.Total, ExpenseDate = order.OrderDate, Description = "Compra " + id.ToString("N"), Category = "Estoque e insumos", EconomicNature = "Estoque", PaymentSource = "Partner", Reference = order.Reference, CreatedBy = user.FindFirstValue(ClaimTypes.NameIdentifier)! }; db.Add(expenditure); }
            var link = new PurchaseFinanceLink { CompanyId = companyId, OrderId = id, ExpenditureId = expenditure?.Id, CreatedForPurchase = expenditure is not null && !input.ExistingExpenditureId.HasValue, PaymentSource = input.PaymentSource, OperationId = input.OperationId, RequestHash = hash, CreatedBy = user.FindFirstValue(ClaimTypes.NameIdentifier)! }; db.Add(link); if (input.PaymentSource == "Company") db.AddRange(installments!.Select((x, i) => new PurchaseInstallment { CompanyId = companyId, OrderId = id, Sequence = i + 1, Amount = x.Amount, DueDate = x.DueDate })); order.Status = "Confirmed"; await db.SaveChangesAsync(); await tx.CommitAsync(); return Results.Created($"/api/companies/{companyId}/purchases/{id}", new { link.Id, link.ExpenditureId });
        });
        g.MapPost("/{id:guid}/payments", async (Guid companyId, Guid id, PurchasePaymentInput input, ClaimsPrincipal user, AppDbContext db) =>
        {
            if (!await Access(db, user, companyId, true)) return Results.NotFound(); if (input.OperationId == Guid.Empty || !FinancialCalculations.IsValidAmount(input.Amount) || input.PaymentDate == default || input.PaymentDate > DateOnly.FromDateTime(DateTime.UtcNow)) return Invalid("Informe valor e data válidos.");
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted); await ReversalEndpoints.Lock(db, companyId);
            var order = await db.Set<PurchaseOrder>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.Id == id); if (order is null) return Results.NotFound(); var previous = await db.Set<PurchasePayment>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.OperationId == input.OperationId); if (previous is not null) return previous.OrderId == id && previous.Amount == input.Amount && previous.PaymentDate == input.PaymentDate && previous.RequestedInstallmentId == input.InstallmentId ? Results.Ok(new { previous.Id }) : Results.Conflict(new { title = "Operação já usada com outros dados." });
            var link = await db.Set<PurchaseFinanceLink>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.OrderId == id); if (link is null || link.PaymentSource != "Company" || (order.Status != "Confirmed" && order.Status != "PartiallyReceived" && order.Status != "Received") || input.PaymentDate < order.OrderDate) return Invalid("Compra ou data inválida para pagamento.");
            var payments = await db.Set<PurchasePayment>().Where(x => x.CompanyId == companyId && x.OrderId == id).ToListAsync(); var reversed = await db.Set<FinancialReversal>().Where(x => x.CompanyId == companyId && x.SourceType == "expenditure").ToListAsync();
            if (payments.Any(x => x.PaymentDate > input.PaymentDate) || reversed.Any(r => payments.Any(p => p.ExpenditureId == r.SourceId) && r.EffectiveDate > input.PaymentDate)) return Invalid("A data não pode anteceder pagamentos ou estornos registrados.");
            var paid = payments.Where(p => !reversed.Any(r => r.SourceId == p.ExpenditureId && r.EffectiveDate <= input.PaymentDate)).Sum(x => x.Amount);
            if (link.ExpenditureId.HasValue && !reversed.Any(r => r.SourceId == link.ExpenditureId.Value && r.EffectiveDate <= input.PaymentDate)) paid += order.Total;
            if (input.Amount > order.Total - paid) return Invalid("Pagamento excede o saldo pendente.");
            var installments = await db.Set<PurchaseInstallment>().Where(x => x.CompanyId == companyId && x.OrderId == id).OrderBy(x => x.DueDate).ThenBy(x => x.Sequence).ToListAsync();
            var selected = input.InstallmentId.HasValue ? installments.SingleOrDefault(x => x.Id == input.InstallmentId.Value) : installments.FirstOrDefault(x => x.Amount > payments.Where(p => p.InstallmentId == x.Id && !reversed.Any(r => r.SourceId == p.ExpenditureId && r.EffectiveDate <= input.PaymentDate)).Sum(p => p.Amount));
            if (selected is null) return Invalid("Parcela inválida ou quitada."); var installmentPaid = payments.Where(p => p.InstallmentId == selected.Id && !reversed.Any(r => r.SourceId == p.ExpenditureId && r.EffectiveDate <= input.PaymentDate)).Sum(p => p.Amount); if (input.Amount > selected.Amount - installmentPaid) return Invalid("Pagamento excede o saldo da parcela.");
            var uid = user.FindFirstValue(ClaimTypes.NameIdentifier)!; var expenditure = new InitialExpenditure { CompanyId = companyId, OperationId = input.OperationId, Amount = input.Amount, ExpenseDate = input.PaymentDate, Description = "Pagamento compra " + id.ToString("N"), Category = "Estoque e insumos", EconomicNature = "Estoque", PaymentSource = "Company", Reference = order.Reference, CreatedBy = uid }; var payment = new PurchasePayment { CompanyId = companyId, OrderId = id, OperationId = input.OperationId, InstallmentId = selected.Id, RequestedInstallmentId = input.InstallmentId, ExpenditureId = expenditure.Id, Amount = input.Amount, PaymentDate = input.PaymentDate, CreatedBy = uid }; db.Add(expenditure); db.Add(payment); await db.SaveChangesAsync(); await tx.CommitAsync(); return Results.Created($"/api/companies/{companyId}/purchases/{id}/payments", new { payment.Id });
        });
    }
}
