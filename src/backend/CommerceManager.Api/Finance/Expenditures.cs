using System.Data;
using System.Security.Claims;
using CommerceManager.Api.Data;
using CommerceManager.Api.Purchasing;
using Microsoft.EntityFrameworkCore;

namespace CommerceManager.Api.Finance;

public sealed class InitialExpenditure
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public Guid OperationId { get; set; }
    public Guid? PartnerId { get; set; }
    public decimal Amount { get; set; }
    public DateOnly ExpenseDate { get; set; }
    public string Description { get; set; } = "";
    public string Category { get; set; } = "";
    public string EconomicNature { get; set; } = "";
    public string PaymentSource { get; set; } = "";
    public string? Reference { get; set; }
    public string CreatedBy { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
public sealed class ReimbursementSettlement
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public Guid ExpenditureId { get; set; }
    public Guid OperationId { get; set; }
    public decimal Amount { get; set; }
    public DateOnly PaymentDate { get; set; }
    public string CreatedBy { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
public sealed record ExpenditureInput(Guid OperationId, Guid? PartnerId, decimal Amount, DateOnly ExpenseDate, string Description, string Category, string EconomicNature, string PaymentSource, string? Reference);
public sealed record SettlementInput(Guid OperationId, decimal Amount, DateOnly PaymentDate);
public static class ExpenditureEndpoints
{
    private static readonly string[] Categories = ["Estoque e insumos", "Equipamentos", "Marketing", "Tecnologia", "Materiais operacionais", "Administrativo", "Outros"];
    private static readonly string[] Natures = ["Aplicação pendente", "Despesa operacional", "Ativo", "Estoque"];
    private static async Task<bool> Access(AppDbContext db, ClaimsPrincipal user, Guid company, bool write = false) => await db.UserCompanies.AnyAsync(x => x.CompanyId == company && x.UserId == user.FindFirstValue(ClaimTypes.NameIdentifier) && (!write || x.Role == "Owner" || x.Role == "Admin"));
    private static IResult Invalid(string message) => Results.ValidationProblem(new Dictionary<string, string[]> { ["finance"] = [message] });
    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static bool Same(InitialExpenditure x, ExpenditureInput i) => x.PartnerId == i.PartnerId && x.Amount == i.Amount && x.ExpenseDate == i.ExpenseDate && x.Description == i.Description.Trim() && x.Category == i.Category && x.EconomicNature == i.EconomicNature && x.PaymentSource == i.PaymentSource && x.Reference == Clean(i.Reference);
    private static object Dto(InitialExpenditure x, decimal paid, bool cancelled = false) => new { cancelled, x.Id, x.PartnerId, x.Amount, x.ExpenseDate, x.Description, x.Category, x.EconomicNature, x.PaymentSource, x.Reference, x.CreatedBy, x.CreatedAt, paid, pending = x.PaymentSource == "Partner" ? x.Amount - paid : 0m, status = x.PaymentSource != "Partner" ? "PaidByCompany" : paid == 0 ? "Pending" : paid == x.Amount ? "Settled" : "PartiallySettled" };
    public static void MapExpenditureEndpoints(this WebApplication app)
    {
        var g = app.MapGroup("/api/companies/{companyId:guid}/expenditures").RequireAuthorization();
        g.MapGet("/", async (Guid companyId, ClaimsPrincipal user, AppDbContext db) =>
        {
            if (!await Access(db, user, companyId)) return Results.NotFound();
            var items = await db.Set<InitialExpenditure>().Where(x => x.CompanyId == companyId).OrderByDescending(x => x.ExpenseDate).ToListAsync();
            var settlements = await db.Set<ReimbursementSettlement>().Where(x => x.CompanyId == companyId).ToListAsync();
            var reversed = await db.Set<FinancialReversal>().Where(x => x.CompanyId == companyId).ToListAsync();
            return Results.Ok(items.Select(x => Dto(x, settlements.Where(y => y.ExpenditureId == x.Id && !reversed.Any(r => r.SourceType == "settlement" && r.SourceId == y.Id)).Sum(y => y.Amount), reversed.Any(r => r.SourceType == "expenditure" && r.SourceId == x.Id))));
        });
        g.MapGet("/cash", async (Guid companyId, ClaimsPrincipal user, AppDbContext db) =>
        {
            if (!await Access(db, user, companyId)) return Results.NotFound();
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var incoming = await db.Set<ContributionCashEntry>().Where(x => x.CompanyId == companyId && x.EffectiveDate <= today).SumAsync(x => (decimal?)x.Amount) ?? 0m;
            var companyPayments = await db.Set<InitialExpenditure>().Where(x => x.CompanyId == companyId && x.PaymentSource == "Company" && x.ExpenseDate <= today).SumAsync(x => (decimal?)x.Amount) ?? 0m;
            var reimbursements = await db.Set<ReimbursementSettlement>().Where(x => x.CompanyId == companyId && x.PaymentDate <= today).SumAsync(x => (decimal?)x.Amount) ?? 0m;
            var obligations = await db.Set<InitialExpenditure>().Where(x => x.CompanyId == companyId && x.PaymentSource == "Partner" && x.ExpenseDate <= today).SumAsync(x => (decimal?)x.Amount) ?? 0m;
            var reversals = await db.Set<FinancialReversal>().Where(x => x.CompanyId == companyId && x.EffectiveDate <= today).ToListAsync();
            var expenditures = await db.Set<InitialExpenditure>().Where(x => x.CompanyId == companyId && x.ExpenseDate <= today).ToListAsync();
            var contributionReversed = reversals.Where(x => x.SourceType == "contribution").Sum(x => x.Amount);
            var companyReversed = reversals.Where(r => r.SourceType == "expenditure" && expenditures.Any(e => e.Id == r.SourceId && e.PaymentSource == "Company")).Sum(x => x.Amount);
            var obligationReversed = reversals.Where(r => r.SourceType == "expenditure" && expenditures.Any(e => e.Id == r.SourceId && e.PaymentSource == "Partner")).Sum(x => x.Amount);
            var settlementReversed = reversals.Where(x => x.SourceType == "settlement").Sum(x => x.Amount);
            var opening = await db.Set<OpeningBalance>().Where(x => x.CompanyId == companyId && x.EffectiveDate <= today).SumAsync(x => (decimal?)x.Amount) ?? 0m;
            incoming += opening;
            incoming -= contributionReversed; companyPayments -= companyReversed; reimbursements -= settlementReversed; obligations -= obligationReversed;
            var companyLinks = await db.Set<PurchaseFinanceLink>().Where(x => x.CompanyId == companyId && x.PaymentSource == "Company").ToListAsync();
            var purchaseOrders = await db.Set<PurchaseOrder>().Where(x => x.CompanyId == companyId && x.OrderDate <= today && x.Status != "Cancelled").ToListAsync();
            var purchasePayments = await db.Set<PurchasePayment>().Where(x => x.CompanyId == companyId && x.PaymentDate <= today).ToListAsync();
            var purchasePending = companyLinks.Sum(link => { var order = purchaseOrders.SingleOrDefault(o => o.Id == link.OrderId); if (order is null) return 0m; var paid = purchasePayments.Where(p => p.OrderId == order.Id && !reversals.Any(r => r.SourceType == "expenditure" && r.SourceId == p.ExpenditureId)).Sum(p => p.Amount); if (link.ExpenditureId.HasValue && expenditures.Any(e => e.Id == link.ExpenditureId.Value) && !reversals.Any(r => r.SourceType == "expenditure" && r.SourceId == link.ExpenditureId.Value)) paid += order.Total; return order.Total - paid; });
            return Results.Ok(new { incoming, outgoing = companyPayments + reimbursements, balance = incoming - companyPayments - reimbursements, pending = obligations - reimbursements, purchasePending, pendingTotal = obligations - reimbursements + purchasePending, reimbursed = reimbursements });
        });
        g.MapGet("/statement", async (Guid companyId, DateOnly? from, DateOnly? to, ClaimsPrincipal user, AppDbContext db) =>
        {
            if (!await Access(db, user, companyId)) return Results.NotFound();
            if (from.HasValue && to.HasValue && from > to) return Invalid("O início do período deve anteceder o fim.");
            var entries = await db.Set<ContributionCashEntry>().Where(x => x.CompanyId == companyId).ToListAsync();
            var expenses = await db.Set<InitialExpenditure>().Where(x => x.CompanyId == companyId && x.PaymentSource == "Company").ToListAsync();
            var settlements = await db.Set<ReimbursementSettlement>().Where(x => x.CompanyId == companyId).ToListAsync();
            var reversals = await db.Set<FinancialReversal>().Where(x => x.CompanyId == companyId).ToListAsync();
            var openings = await db.Set<OpeningBalance>().Where(x => x.CompanyId == companyId).ToListAsync();
            var purchaseLinks = await db.Set<PurchaseFinanceLink>().Where(x => x.CompanyId == companyId).ToListAsync();
            var purchasePayments = await db.Set<PurchasePayment>().Where(x => x.CompanyId == companyId).ToListAsync();
            Guid? PurchaseForExpense(Guid expenseId) => purchasePayments.Where(p => p.ExpenditureId == expenseId).Select(p => (Guid?)p.OrderId).SingleOrDefault() ?? purchaseLinks.Where(l => l.ExpenditureId == expenseId && l.DetachedAt == null).Select(l => (Guid?)l.OrderId).SingleOrDefault();
            var movements = openings.Select(x => new { id = x.Id, date = x.EffectiveDate, description = "Ajuste de abertura: " + x.Reason, amount = x.Amount, sourceId = x.Id, purchaseId = (Guid?)null, createdBy = x.CreatedBy, createdAt = x.CreatedAt }).Concat(entries.Select(x => new { id = x.Id, date = x.EffectiveDate, description = "Aporte", amount = x.Amount, sourceId = x.ContributionId, purchaseId = (Guid?)null, createdBy = x.CreatedBy, createdAt = x.CreatedAt }))
                .Concat(expenses.Select(x => new { id = x.Id, date = x.ExpenseDate, description = "Aplicação: " + x.Description, amount = -x.Amount, sourceId = x.Id, purchaseId = PurchaseForExpense(x.Id), createdBy = x.CreatedBy, createdAt = x.CreatedAt }))
                .Concat(settlements.Select(x => new { id = x.Id, date = x.PaymentDate, description = "Reembolso", amount = -x.Amount, sourceId = x.ExpenditureId, purchaseId = PurchaseForExpense(x.ExpenditureId), createdBy = x.CreatedBy, createdAt = x.CreatedAt }))
                .Concat(reversals.Where(x => x.SourceType == "contribution" || x.SourceType == "settlement" || (x.SourceType == "expenditure" && expenses.Any(e => e.Id == x.SourceId))).Select(x => new { id = x.Id, date = x.EffectiveDate, description = "Estorno: " + x.Reason, amount = x.SourceType == "contribution" ? -x.Amount : x.Amount, sourceId = x.SourceId, purchaseId = x.SourceType == "contribution" ? null : x.SourceType == "settlement" ? PurchaseForExpense(settlements.Single(z => z.Id == x.SourceId).ExpenditureId) : PurchaseForExpense(x.SourceId), createdBy = x.CreatedBy, createdAt = x.CreatedAt }));
            return Results.Ok(movements.Where(x => x.date <= DateOnly.FromDateTime(DateTime.UtcNow) && (!from.HasValue || x.date >= from) && (!to.HasValue || x.date <= to)).OrderByDescending(x => x.date).ThenByDescending(x => x.createdAt));
        });
        g.MapGet("/{id:guid}/settlements", async (Guid companyId, Guid id, ClaimsPrincipal user, AppDbContext db) =>
        {
            if (!await Access(db, user, companyId) || !await db.Set<InitialExpenditure>().AnyAsync(x => x.CompanyId == companyId && x.Id == id)) return Results.NotFound();
            return Results.Ok(await db.Set<ReimbursementSettlement>().Where(x => x.CompanyId == companyId && x.ExpenditureId == id).OrderBy(x => x.CreatedAt).Select(x => new { x.Id, x.Amount, x.PaymentDate, x.CreatedAt, x.CreatedBy }).ToListAsync());
        });
        g.MapPost("/", async (Guid companyId, ExpenditureInput input, ClaimsPrincipal user, AppDbContext db) =>
        {
            if (!await Access(db, user, companyId, true)) return Results.NotFound();
            if (input.OperationId == Guid.Empty || !FinancialCalculations.IsValidAmount(input.Amount) || input.ExpenseDate == default || string.IsNullOrWhiteSpace(input.Description) || input.Description.Trim().Length > 500 || !Categories.Contains(input.Category) || !Natures.Contains(input.EconomicNature) || (input.PaymentSource != "Partner" && input.PaymentSource != "Company") || (input.PaymentSource == "Partner") != input.PartnerId.HasValue || (Clean(input.Reference)?.Length ?? 0) > 200) return Invalid("Confira os dados da aplicação.");
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            var lockName = $"commerce-finance-{companyId:D}";
            await db.Database.ExecuteSqlInterpolatedAsync($"DECLARE @result int; EXEC @result = sp_getapplock @Resource={lockName}, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000; IF @result < 0 THROW 51000, 'Não foi possível obter bloqueio financeiro.', 1;");
            var existing = await db.Set<InitialExpenditure>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.OperationId == input.OperationId);
            if (existing is not null) return Same(existing, input) ? Results.Ok(Dto(existing, 0)) : Results.Conflict(new { title = "Operação já usada com outros dados." });
            if (input.PartnerId is Guid partner && !await db.Set<BusinessPartner>().AnyAsync(x => x.CompanyId == companyId && x.Id == partner && x.Active && x.JoinedAt <= input.ExpenseDate)) return Invalid("Sócio inválido para esta empresa ou data.");
            var item = new InitialExpenditure { CompanyId = companyId, OperationId = input.OperationId, PartnerId = input.PartnerId, Amount = input.Amount, ExpenseDate = input.ExpenseDate, Description = input.Description.Trim(), Category = input.Category, EconomicNature = input.EconomicNature, PaymentSource = input.PaymentSource, Reference = Clean(input.Reference), CreatedBy = user.FindFirstValue(ClaimTypes.NameIdentifier)! };
            db.Add(item); await db.SaveChangesAsync(); await tx.CommitAsync(); return Results.Created($"/api/companies/{companyId}/expenditures/{item.Id}", Dto(item, 0));
        });
        g.MapPost("/{id:guid}/settlements", async (Guid companyId, Guid id, SettlementInput input, ClaimsPrincipal user, AppDbContext db) =>
        {
            if (!await Access(db, user, companyId, true)) return Results.NotFound();
            if (input.OperationId == Guid.Empty || !FinancialCalculations.IsValidAmount(input.Amount) || input.PaymentDate == default || input.PaymentDate > DateOnly.FromDateTime(DateTime.UtcNow)) return Invalid("Informe valor e data válidos.");
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            var lockName = $"commerce-finance-{companyId:D}";
            await db.Database.ExecuteSqlInterpolatedAsync($"DECLARE @result int; EXEC @result = sp_getapplock @Resource={lockName}, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000; IF @result < 0 THROW 51000, 'Não foi possível obter bloqueio financeiro.', 1;");
            var expenditure = await db.Set<InitialExpenditure>().FromSqlInterpolated($"SELECT * FROM [InitialExpenditure] WITH (UPDLOCK, HOLDLOCK) WHERE [CompanyId] = {companyId} AND [Id] = {id}").SingleOrDefaultAsync();
            if (expenditure is null) return Results.NotFound();
            var previous = await db.Set<ReimbursementSettlement>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.OperationId == input.OperationId);
            if (previous is not null) return previous.ExpenditureId == id && previous.Amount == input.Amount && previous.PaymentDate == input.PaymentDate ? Results.Ok(new { previous.Id }) : Results.Conflict(new { title = "Operação já usada com outros dados." });
            if (await db.Set<FinancialReversal>().AnyAsync(x => x.CompanyId == companyId && x.SourceType == "expenditure" && x.SourceId == id)) return Results.Conflict(new { title = "A aplicação foi cancelada." });
            var existingPayments = await db.Set<ReimbursementSettlement>().Where(x => x.CompanyId == companyId && x.ExpenditureId == id).ToListAsync();
            var reversedPayments = await db.Set<FinancialReversal>().Where(x => x.CompanyId == companyId && x.SourceType == "settlement").ToListAsync();
            if (existingPayments.Any(x => x.PaymentDate > input.PaymentDate) || reversedPayments.Any(x => existingPayments.Any(p => p.Id == x.SourceId) && x.EffectiveDate > input.PaymentDate)) return Invalid("A data não pode anteceder pagamentos ou estornos já registrados.");
            if (expenditure.PaymentSource != "Partner" || input.PaymentDate < expenditure.ExpenseDate) return Invalid("Data ou obrigação inválida.");
            var paid = existingPayments.Where(x => !reversedPayments.Any(r => r.SourceId == x.Id && r.EffectiveDate <= input.PaymentDate)).Sum(x => x.Amount);
            if (input.Amount > expenditure.Amount - paid) return Invalid("O pagamento excede o saldo pendente.");
            var settlement = new ReimbursementSettlement { CompanyId = companyId, ExpenditureId = id, OperationId = input.OperationId, Amount = input.Amount, PaymentDate = input.PaymentDate, CreatedBy = user.FindFirstValue(ClaimTypes.NameIdentifier)! };
            db.Add(settlement); await db.SaveChangesAsync(); await tx.CommitAsync(); return Results.Created($"/api/companies/{companyId}/expenditures/{id}/settlements", new { settlement.Id });
        });
    }
}
