using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CommerceManager.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace CommerceManager.IntegrationTests;

public class FoundationTests
{
    [Fact]
    public async Task CompanyCreation_SavesPartnersAndInitialCapitalTogether()
    {
        var connection = Environment.GetEnvironmentVariable("COMMERCE_TEST_CONNECTION") ?? throw new InvalidOperationException("Defina COMMERCE_TEST_CONNECTION para banco de testes dedicado.");
        Environment.SetEnvironmentVariable("ConnectionStrings__CommerceManager", connection);
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseEnvironment("Development"));
        using (var scope = factory.Services.CreateScope()) await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        var credentials = new { Email = $"company-{Guid.NewGuid():N}@example.com", Password = "Test-Password123!", Name = "Teste", Phone = "11999999999", ConfirmPassword = "Test-Password123!" };
        Assert.Equal(HttpStatusCode.Created, (await Send(client, HttpMethod.Post, "/api/auth/register", credentials)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(client, HttpMethod.Post, "/api/auth/login", credentials)).StatusCode);
        var partners = new[] { new { Name = "Ana", PersonType = "Individual", JoinedAt = "2025-01-01", InitialCapital = 1000m, CapitalEffectiveDate = "2025-01-01" }, new { Name = "Empresa sócia", PersonType = "Company", JoinedAt = "2025-01-01", InitialCapital = 500m, CapitalEffectiveDate = "2025-01-02" } };
        var company = new { Name = "Empresa inicial", Currency = "BRL", TimeZone = "America/Sao_Paulo", Partners = partners };
        var invalid = company with { Partners = new[] { partners[0] with { InitialCapital = -1m } } };
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(client, HttpMethod.Post, "/api/companies", invalid)).StatusCode);
        var futureDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2).ToString("yyyy-MM-dd");
        var future = company with { Partners = new[] { partners[0] with { JoinedAt = futureDate, CapitalEffectiveDate = futureDate } } };
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(client, HttpMethod.Post, "/api/companies", future)).StatusCode);
        Assert.Empty(await client.GetFromJsonAsync<JsonElement[]>("/api/companies") ?? []);
        var response = await Send(client, HttpMethod.Post, "/api/companies", company);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        using var check = factory.Services.CreateScope();
        var db = check.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(2, await db.Set<CommerceManager.Api.BusinessPartner>().CountAsync(x => x.CompanyId == id));
        Assert.Equal(1500m, await db.Set<CommerceManager.Api.Finance.CapitalContribution>().Where(x => x.CompanyId == id).SumAsync(x => x.Amount));
        Assert.Equal(1500m, await db.Set<CommerceManager.Api.Finance.ContributionCashEntry>().Where(x => x.CompanyId == id).SumAsync(x => x.Amount));
    }

    [Fact]
    public async Task Contributions_AreAtomicIdempotentAndTenantIsolated()
    {
        var connection = Environment.GetEnvironmentVariable("COMMERCE_TEST_CONNECTION") ?? throw new InvalidOperationException("Defina COMMERCE_TEST_CONNECTION para banco de testes dedicado.");
        Environment.SetEnvironmentVariable("ConnectionStrings__CommerceManager", connection);
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseEnvironment("Development"));
        using (var scope = factory.Services.CreateScope()) await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        using var outsider = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        var a = new { Email = $"contribution-{Guid.NewGuid():N}@example.com", Password = "Test-Password123!", Name = "Teste", Phone = "11999999999", ConfirmPassword = "Test-Password123!" };
        var b = new { Email = $"outside-{Guid.NewGuid():N}@example.com", Password = "Test-Password123!", Name = "Teste", Phone = "11999999999", ConfirmPassword = "Test-Password123!" };
        Assert.Equal(HttpStatusCode.Created, (await Send(client, HttpMethod.Post, "/api/auth/register", a)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(client, HttpMethod.Post, "/api/auth/login", a)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Send(outsider, HttpMethod.Post, "/api/auth/register", b)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(outsider, HttpMethod.Post, "/api/auth/login", b)).StatusCode);
        var company = new { Name = "Empresa", Currency = "BRL", TimeZone = "America/Sao_Paulo" };
        var c1 = (await (await Send(client, HttpMethod.Post, "/api/companies", company)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var c2 = (await (await Send(client, HttpMethod.Post, "/api/companies", company)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var partner = new { PersonType = "Individual", Name = "Ana", DisplayName = "Ana", TaxIdentifier = (string?)null, Email = (string?)null, Phone = (string?)null, JoinedAt = "2024-01-01", Notes = (string?)null };
        var partnerId = (await (await Send(client, HttpMethod.Post, $"/api/companies/{c1}/partners", partner)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var path = $"/api/companies/{c1}/contributions";
        var contribution = new { OperationId = Guid.NewGuid(), PartnerId = partnerId, Amount = 2000m, EffectiveDate = "2025-01-01", Description = "Capital inicial", Reference = "doc" };
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(client, HttpMethod.Post, path, contribution with { Amount = 0m })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(client, HttpMethod.Post, $"/api/companies/{c2}/contributions", contribution)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(outsider, HttpMethod.Post, path, contribution)).StatusCode);
        var first = await Send(client, HttpMethod.Post, path, contribution); Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var id = (await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await Send(client, HttpMethod.Post, path, contribution)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(client, HttpMethod.Post, path, contribution with { Amount = 3000m })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync($"{path}/{id}")).StatusCode);
        var summary = await client.GetFromJsonAsync<JsonElement>($"{path}/summary?asOf=2025-12-31");
        Assert.Equal(2000m, summary.GetProperty("totalCapital").GetDecimal());
        Assert.Equal(100m, summary.GetProperty("partners")[0].GetProperty("percentage").GetDecimal());
        using var check = factory.Services.CreateScope();
        var db = check.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.Set<CommerceManager.Api.Finance.CapitalContribution>().CountAsync(x => x.CompanyId == c1));
        Assert.Equal(2000m, await db.Set<CommerceManager.Api.Finance.ContributionCashEntry>().Where(x => x.CompanyId == c1).SumAsync(x => x.Amount));
        var failedOperation = contribution with { OperationId = Guid.NewGuid(), Amount = 100m };
        await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER [test_reject_cash] ON [ContributionCashEntry] AFTER INSERT AS THROW 51000, 'test failure', 1");
        try
        {
            Assert.Equal(HttpStatusCode.InternalServerError, (await Send(client, HttpMethod.Post, path, failedOperation)).StatusCode);
            Assert.False(await db.Set<CommerceManager.Api.Finance.CapitalContribution>().AnyAsync(x => x.CompanyId == c1 && x.OperationId == failedOperation.OperationId));
        }
        finally { await db.Database.ExecuteSqlRawAsync("DROP TRIGGER [test_reject_cash]"); }
        var simultaneous = contribution with { OperationId = Guid.NewGuid(), Amount = 500m };
        var responses = await Task.WhenAll(Send(client, HttpMethod.Post, path, simultaneous), Send(client, HttpMethod.Post, path, simultaneous));
        Assert.All(responses, r => Assert.True(r.StatusCode is HttpStatusCode.Created or HttpStatusCode.OK));
        Assert.Equal(1, await db.Set<CommerceManager.Api.Finance.CapitalContribution>().CountAsync(x => x.CompanyId == c1 && x.OperationId == simultaneous.OperationId));
        Assert.Equal(2500m, await db.Set<CommerceManager.Api.Finance.ContributionCashEntry>().Where(x => x.CompanyId == c1).SumAsync(x => x.Amount));
        var expenses = $"/api/companies/{c1}/expenditures";
        var expense = new { OperationId = Guid.NewGuid(), PartnerId = (Guid?)partnerId, Amount = 500m, ExpenseDate = "2025-02-01", Description = "Compra pessoal", Category = "Outros", EconomicNature = "Aplicação pendente", PaymentSource = "Partner", Reference = "recibo" };
        var expenseResponse = await Send(client, HttpMethod.Post, expenses, expense); Assert.Equal(HttpStatusCode.Created, expenseResponse.StatusCode);
        var expenseId = (await expenseResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await Send(client, HttpMethod.Post, expenses, expense)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(outsider, HttpMethod.Post, expenses, expense)).StatusCode);
        var cashBefore = await client.GetFromJsonAsync<JsonElement>($"{expenses}/cash"); Assert.Equal(2500m, cashBefore.GetProperty("balance").GetDecimal()); Assert.Equal(500m, cashBefore.GetProperty("pending").GetDecimal());
        var payment = new { OperationId = Guid.NewGuid(), Amount = 200m, PaymentDate = "2025-02-02" };
        var payments = await Task.WhenAll(Send(client, HttpMethod.Post, $"{expenses}/{expenseId}/settlements", payment), Send(client, HttpMethod.Post, $"{expenses}/{expenseId}/settlements", payment));
        Assert.All(payments, response => Assert.True(response.StatusCode is HttpStatusCode.Created or HttpStatusCode.OK));
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(client, HttpMethod.Post, $"{expenses}/{expenseId}/settlements", payment with { OperationId = Guid.NewGuid(), Amount = 301m })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Send(client, HttpMethod.Post, $"{expenses}/{expenseId}/settlements", payment with { OperationId = Guid.NewGuid(), Amount = 300m })).StatusCode);
        var cashAfter = await client.GetFromJsonAsync<JsonElement>($"{expenses}/cash"); Assert.Equal(2000m, cashAfter.GetProperty("balance").GetDecimal()); Assert.Equal(0m, cashAfter.GetProperty("pending").GetDecimal());
        var maliciousId = Guid.NewGuid(); var maliciousOperation = Guid.NewGuid(); var timestamp = DateTimeOffset.UtcNow;
        await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(async () => await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO [FinancialReversal] ([Id],[CompanyId],[OperationId],[SourceType],[SourceId],[Amount],[EffectiveDate],[Reason],[CreatedBy],[CreatedAt]) VALUES ({maliciousId},{c2},{maliciousOperation},{"contribution"},{id},{2000m},{new DateOnly(2025, 3, 1)},{"inválido"},{"teste"},{timestamp})"));
        maliciousId = Guid.NewGuid(); maliciousOperation = Guid.NewGuid();
        await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(async () => await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO [FinancialReversal] ([Id],[CompanyId],[OperationId],[SourceType],[SourceId],[Amount],[EffectiveDate],[Reason],[CreatedBy],[CreatedAt]) VALUES ({maliciousId},{c1},{maliciousOperation},{"invalid"},{id},{2000m},{new DateOnly(2025, 3, 1)},{"inválido"},{"teste"},{timestamp})"));
        maliciousId = Guid.NewGuid(); maliciousOperation = Guid.NewGuid(); var nonexistent = Guid.NewGuid();
        await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(async () => await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO [FinancialReversal] ([Id],[CompanyId],[OperationId],[SourceType],[SourceId],[Amount],[EffectiveDate],[Reason],[CreatedBy],[CreatedAt]) VALUES ({maliciousId},{c1},{maliciousOperation},{"contribution"},{nonexistent},{2000m},{new DateOnly(2025, 3, 1)},{"inválido"},{"teste"},{timestamp})"));
        var reversals = $"/api/companies/{c1}/financial-reversals";
        var reversal = new { OperationId = Guid.NewGuid(), EffectiveDate = "2025-03-01", Reason = "Correção de lançamento" };
        Assert.Equal(HttpStatusCode.NotFound, (await Send(outsider, HttpMethod.Post, $"{reversals}/contribution/{id}", reversal)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Send(client, HttpMethod.Post, $"{reversals}/contribution/{id}", reversal)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(client, HttpMethod.Post, $"{reversals}/contribution/{id}", reversal)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(client, HttpMethod.Post, $"{reversals}/contribution/{id}", reversal with { OperationId = Guid.NewGuid() })).StatusCode);
        var historic = await client.GetFromJsonAsync<JsonElement>($"{path}/summary?asOf=2025-02-01"); Assert.Equal(2500m, historic.GetProperty("totalCapital").GetDecimal());
        var current = await client.GetFromJsonAsync<JsonElement>($"{path}/summary?asOf=2025-12-31"); Assert.Equal(500m, current.GetProperty("totalCapital").GetDecimal());
        var entries = await client.GetFromJsonAsync<JsonElement>(path); Assert.Equal(2, entries.GetArrayLength());
        Assert.Equal(HttpStatusCode.Conflict, (await Send(client, HttpMethod.Post, $"{reversals}/expenditure/{expenseId}", reversal with { OperationId = Guid.NewGuid() })).StatusCode);
        var settlementRows = await client.GetFromJsonAsync<JsonElement>($"{expenses}/{expenseId}/settlements");
        foreach (var row in settlementRows.EnumerateArray())
        {
            var settlementId = row.GetProperty("id").GetGuid();
            var settlementReversal = reversal with { OperationId = Guid.NewGuid() };
            Assert.Equal(HttpStatusCode.Created, (await Send(client, HttpMethod.Post, $"{reversals}/settlement/{settlementId}", settlementReversal)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Send(client, HttpMethod.Post, $"{reversals}/settlement/{settlementId}", settlementReversal)).StatusCode);
        }
        var reopened = await client.GetFromJsonAsync<JsonElement>($"{expenses}/cash"); Assert.Equal(500m, reopened.GetProperty("pending").GetDecimal());
        var cancel = reversal with { OperationId = Guid.NewGuid() };
        Assert.Equal(HttpStatusCode.Created, (await Send(client, HttpMethod.Post, $"{reversals}/expenditure/{expenseId}", cancel)).StatusCode);
        var cancelledCash = await client.GetFromJsonAsync<JsonElement>($"{expenses}/cash"); Assert.Equal(0m, cancelledCash.GetProperty("pending").GetDecimal());
        Assert.Equal(HttpStatusCode.Conflict, (await Send(client, HttpMethod.Post, $"{expenses}/{expenseId}/settlements", payment with { OperationId = Guid.NewGuid() })).StatusCode);
        var opening = new { OperationId = Guid.NewGuid(), Amount = 100m, EffectiveDate = "2025-01-01", Reason = "Saldo inicial comprovado" };
        Assert.Equal(HttpStatusCode.Created, (await Send(client, HttpMethod.Post, $"/api/companies/{c1}/opening-balance", opening)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(client, HttpMethod.Post, $"/api/companies/{c1}/opening-balance", opening)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(client, HttpMethod.Post, $"/api/companies/{c1}/opening-balance", opening with { OperationId = Guid.NewGuid() })).StatusCode);
        var openingCash = await client.GetFromJsonAsync<JsonElement>($"{expenses}/cash"); Assert.Equal(600m, openingCash.GetProperty("balance").GetDecimal());
        var statement = await client.GetFromJsonAsync<JsonElement>($"{expenses}/statement?from=2025-01-01&to=2025-12-31");
        Assert.Contains(statement.EnumerateArray(), row => row.GetProperty("description").GetString()!.StartsWith("Ajuste de abertura"));
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await Send(client, HttpMethod.Delete, $"{path}/{id}", null)).StatusCode);
    }
    [Fact]
    public async Task Partners_RespectTenantAndLifecycle()
    {
        var connection = Environment.GetEnvironmentVariable("COMMERCE_TEST_CONNECTION") ?? throw new InvalidOperationException("Defina COMMERCE_TEST_CONNECTION para um banco de testes dedicado.");
        Environment.SetEnvironmentVariable("ConnectionStrings__CommerceManager", connection);
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseEnvironment("Development"));
        using (var scope = factory.Services.CreateScope()) await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
        using var alice = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        using var bob = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        var a = new { Email = $"partner-a-{Guid.NewGuid():N}@example.com", Password = "Test-Password123!", Name = "Teste", Phone = "11999999999", ConfirmPassword = "Test-Password123!" };
        var b = new { Email = $"partner-b-{Guid.NewGuid():N}@example.com", Password = "Test-Password123!", Name = "Teste", Phone = "11999999999", ConfirmPassword = "Test-Password123!" };
        Assert.Equal(HttpStatusCode.Created, (await Send(alice, HttpMethod.Post, "/api/auth/register", a)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(alice, HttpMethod.Post, "/api/auth/login", a)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Send(bob, HttpMethod.Post, "/api/auth/register", b)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(bob, HttpMethod.Post, "/api/auth/login", b)).StatusCode);
        var company = new { Name = "Empresa", Currency = "BRL", TimeZone = "America/Sao_Paulo" };
        var c1 = (await (await Send(alice, HttpMethod.Post, "/api/companies", company)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var c2 = (await (await Send(alice, HttpMethod.Post, "/api/companies", company)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var catalog = $"/api/companies/{c1}/catalog";
        var categoryResult = await Send(alice, HttpMethod.Post, $"{catalog}/categories", new { Name = "Categoria" });
        Assert.Equal(HttpStatusCode.Created, categoryResult.StatusCode);
        var categoryId = (await categoryResult.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var supplierResult = await Send(alice, HttpMethod.Post, $"{catalog}/suppliers", new { Name = "Fornecedor", TaxIdentifier = "11.222.333/0001-81" }); Assert.Equal(HttpStatusCode.Created, supplierResult.StatusCode);
        var supplierId = (await supplierResult.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(alice, HttpMethod.Post, $"{catalog}/suppliers", new { Name = "Inválido", TaxIdentifier = "11111111111" })).StatusCode);
        var product = new { Sku = "ABC", Name = "Produto", Description = (string?)null, CategoryId = (Guid?)categoryId, Type = "Resale", Unit = "unit", Barcode = (string?)null, Price = (decimal?)10m, MinimumStock = 0m, DesiredStock = 0m, LeadDays = 0, TrackExpiry = false };
        var productResult = await Send(alice, HttpMethod.Post, $"{catalog}/products", product); Assert.Equal(HttpStatusCode.Created, productResult.StatusCode);
        var productId = (await productResult.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await Send(alice, HttpMethod.Put, $"{catalog}/categories/{categoryId}", new { Name = "Categoria atualizada" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(bob, HttpMethod.Put, $"{catalog}/categories/{categoryId}", new { Name = "Outro usuário" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(alice, HttpMethod.Put, $"/api/companies/{c2}/catalog/products/{productId}/suppliers/{supplierId}", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(alice, HttpMethod.Put, $"{catalog}/suppliers/{supplierId}", new { Name = "Fornecedor atualizado", LegalName = "Razão", TaxIdentifier = "11.222.333/0001-81", Email = "fornecedor@example.com", Phone = "123", Address = "Endereço", Notes = "Notas" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(alice, HttpMethod.Put, $"{catalog}/products/{productId}/suppliers/{supplierId}", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(alice, HttpMethod.Put, $"{catalog}/products/{productId}/suppliers/{supplierId}", null)).StatusCode);
        var linked = await alice.GetFromJsonAsync<JsonElement>($"{catalog}/products/{productId}/suppliers"); Assert.Equal(1, linked.GetArrayLength());
        Assert.Equal(HttpStatusCode.NoContent, (await Send(alice, HttpMethod.Put, $"{catalog}/products/{productId}", product with { Price = 12m })).StatusCode);
        var priceHistory = await alice.GetFromJsonAsync<JsonElement>($"{catalog}/products/{productId}/prices"); Assert.Equal(2, priceHistory.GetArrayLength());
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(alice, HttpMethod.Post, $"{catalog}/products", product with { Sku = "abc" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(alice, HttpMethod.Post, $"/api/companies/{c2}/catalog/products", product)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Send(alice, HttpMethod.Post, $"/api/companies/{c2}/catalog/products", product with { CategoryId = null })).StatusCode);
        var purchasePath = $"/api/companies/{c1}/purchases";
        var draft = new { OperationId = Guid.NewGuid(), SupplierId = supplierId, OrderDate = "2025-01-01", Reference = "NF", Notes = "rascunho", AdditionalCosts = 5m, Lines = new[] { new { ProductId = productId, Quantity = 2m, UnitPrice = 10m, Discount = 0m } } };
        var purchase = await Send(alice, HttpMethod.Post, purchasePath, draft); Assert.Equal(HttpStatusCode.Created, purchase.StatusCode);
        var purchaseId = (await purchase.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await Send(alice, HttpMethod.Post, purchasePath, draft)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(alice, HttpMethod.Post, purchasePath, draft with { AdditionalCosts = 6m })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync($"{purchasePath}/{purchaseId}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(alice, HttpMethod.Post, $"/api/companies/{c2}/purchases", draft with { OperationId = Guid.NewGuid() })).StatusCode);
        var purchaseDetail = await alice.GetFromJsonAsync<JsonElement>($"{purchasePath}/{purchaseId}"); Assert.Equal("Draft", purchaseDetail.GetProperty("status").GetString()); Assert.Equal(25m, purchaseDetail.GetProperty("total").GetDecimal());
        using (var draftScope = factory.Services.CreateScope()) { var db = draftScope.ServiceProvider.GetRequiredService<AppDbContext>(); Assert.False(await db.Set<CommerceManager.Api.Finance.InitialExpenditure>().AnyAsync(x => x.CompanyId == c1)); Assert.Equal(1, await db.Set<CommerceManager.Api.Purchasing.PurchaseOrder>().CountAsync(x => x.CompanyId == c1)); }
        var confirm = new { OperationId = Guid.NewGuid(), PaymentSource = "Company", PartnerId = (Guid?)null, ExistingExpenditureId = (Guid?)null, Installments = new[] { new { Amount = 10m, DueDate = "2025-02-01" }, new { Amount = 15m, DueDate = "2025-03-01" } } };
        Assert.Equal(HttpStatusCode.Created, (await Send(alice, HttpMethod.Post, $"{purchasePath}/{purchaseId}/confirm", confirm)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(alice, HttpMethod.Post, $"{purchasePath}/{purchaseId}/confirm", confirm)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(bob, HttpMethod.Post, $"{purchasePath}/{purchaseId}/confirm", confirm)).StatusCode);
        using (var confirmedScope = factory.Services.CreateScope()) { var db = confirmedScope.ServiceProvider.GetRequiredService<AppDbContext>(); Assert.False(await db.Set<CommerceManager.Api.Finance.InitialExpenditure>().AnyAsync(x => x.CompanyId == c1)); }
        var installmentList = await alice.GetFromJsonAsync<JsonElement>($"{purchasePath}/{purchaseId}/installments"); Assert.Equal(2, installmentList.GetArrayLength()); Assert.Equal("2025-02-01", installmentList[0].GetProperty("dueDate").GetString());
        var orderLineId = purchaseDetail.GetProperty("lines")[0].GetProperty("id").GetGuid();
        var receipt = new { OperationId = Guid.NewGuid(), ReceivedAt = "2025-01-02", Lines = new[] { new { OrderLineId = orderLineId, Quantity = 1m, Batch = "A", ExpiresAt = (string?)null } } };
        Assert.Equal(HttpStatusCode.Created, (await Send(alice, HttpMethod.Post, $"{purchasePath}/{purchaseId}/receipts", receipt)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(alice, HttpMethod.Post, $"{purchasePath}/{purchaseId}/receipts", receipt)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(alice, HttpMethod.Post, $"{purchasePath}/{purchaseId}/receipts", receipt with { OperationId = Guid.NewGuid(), Lines = new[] { new { OrderLineId = orderLineId, Quantity = 2m, Batch = "B", ExpiresAt = (string?)null } } })).StatusCode);
        using (var failedReceiptScope = factory.Services.CreateScope())
        {
            var db = failedReceiptScope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER [test_receipt_stock_failure] ON [StockMovement] AFTER INSERT AS THROW 51000, 'test failure', 1");
            try { Assert.Equal(HttpStatusCode.InternalServerError, (await Send(alice, HttpMethod.Post, $"{purchasePath}/{purchaseId}/receipts", receipt with { OperationId = Guid.NewGuid() })).StatusCode); }
            finally { await db.Database.ExecuteSqlRawAsync("DROP TRIGGER [test_receipt_stock_failure]"); }
            Assert.Equal(1, await db.Set<CommerceManager.Api.Inventory.GoodsReceipt>().CountAsync(x => x.CompanyId == c1 && x.OrderId == purchaseId));
        }
        Assert.Equal(HttpStatusCode.Created, (await Send(alice, HttpMethod.Post, $"{purchasePath}/{purchaseId}/receipts", receipt with { OperationId = Guid.NewGuid() })).StatusCode);
        var receiptHistory = await alice.GetFromJsonAsync<JsonElement>($"{purchasePath}/{purchaseId}/receipts"); Assert.Equal(2, receiptHistory.GetArrayLength()); var reversedReceiptId = receiptHistory[0].GetProperty("id").GetGuid();
        var reverseReceipt = new { OperationId = Guid.NewGuid(), EffectiveDate = "2025-01-02", Reason = "Conferência" };
        Assert.Equal(HttpStatusCode.Created, (await Send(alice, HttpMethod.Post, $"{purchasePath}/{purchaseId}/receipts/{reversedReceiptId}/reverse", reverseReceipt)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(alice, HttpMethod.Post, $"{purchasePath}/{purchaseId}/receipts/{reversedReceiptId}/reverse", reverseReceipt)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(alice, HttpMethod.Post, $"{purchasePath}/{purchaseId}/receipts/{reversedReceiptId}/reverse", reverseReceipt with { OperationId = Guid.NewGuid() })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Send(alice, HttpMethod.Post, $"{purchasePath}/{purchaseId}/receipts", receipt with { OperationId = Guid.NewGuid() })).StatusCode);
        var lots = await alice.GetFromJsonAsync<JsonElement>($"/api/companies/{c1}/inventory/lots"); Assert.Equal(3, lots.GetArrayLength()); Assert.Equal(25m, lots.EnumerateArray().Where(x => !x.GetProperty("receiptReversed").GetBoolean()).Sum(x => x.GetProperty("acquisitionCost").GetDecimal())); Assert.Equal(2m, lots.EnumerateArray().Sum(x => x.GetProperty("balance").GetDecimal()));
        var buyPayment = new { OperationId = Guid.NewGuid(), Amount = 10m, PaymentDate = "2025-01-02" };
        var paymentResponses = await Task.WhenAll(Send(alice, HttpMethod.Post, $"{purchasePath}/{purchaseId}/payments", buyPayment), Send(alice, HttpMethod.Post, $"{purchasePath}/{purchaseId}/payments", buyPayment));
        Assert.All(paymentResponses, response => Assert.True(response.StatusCode is HttpStatusCode.Created or HttpStatusCode.OK));
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(alice, HttpMethod.Post, $"{purchasePath}/{purchaseId}/payments", buyPayment with { OperationId = Guid.NewGuid(), Amount = 16m })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Send(alice, HttpMethod.Post, $"{purchasePath}/{purchaseId}/payments", buyPayment with { OperationId = Guid.NewGuid(), Amount = 15m })).StatusCode);
        installmentList = await alice.GetFromJsonAsync<JsonElement>($"{purchasePath}/{purchaseId}/installments"); Assert.All(installmentList.EnumerateArray(), i => Assert.Equal(0m, i.GetProperty("pending").GetDecimal()));
        var purchaseStatement = await alice.GetFromJsonAsync<JsonElement>($"/api/companies/{c1}/expenditures/statement?from=2025-01-01&to=2025-12-31"); Assert.Equal(2, purchaseStatement.EnumerateArray().Count(x => x.TryGetProperty("purchaseId", out var p) && p.ValueKind == JsonValueKind.String && p.GetGuid() == purchaseId));
        var forbiddenCancel = new { OperationId = Guid.NewGuid(), EffectiveDate = "2025-01-03", Reason = "Teste" };
        Assert.Equal(HttpStatusCode.Conflict, (await Send(alice, HttpMethod.Post, $"{purchasePath}/{purchaseId}/cancel", forbiddenCancel)).StatusCode);
        using (var paymentScope = factory.Services.CreateScope()) { var db = paymentScope.ServiceProvider.GetRequiredService<AppDbContext>(); Assert.Equal(25m, await db.Set<CommerceManager.Api.Finance.InitialExpenditure>().Where(x => x.CompanyId == c1).SumAsync(x => x.Amount)); Assert.Equal(2, await db.Set<CommerceManager.Api.Purchasing.PurchasePayment>().CountAsync(x => x.CompanyId == c1)); }
        Assert.Equal(HttpStatusCode.NoContent, (await Send(alice, HttpMethod.Patch, $"{catalog}/categories/{categoryId}/deactivate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(alice, HttpMethod.Put, $"{catalog}/products/{productId}", product with { Price = 12m, Name = "Nome alterado" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(alice, HttpMethod.Post, $"{catalog}/products", product with { Sku = "NOVO" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync($"{catalog}/products/{productId}")).StatusCode);
        var inventory = $"/api/companies/{c1}/inventory";
        var adjustIn = new { OperationId = Guid.NewGuid(), ProductId = productId, Quantity = 10m, UnitCost = (decimal?)10m, EffectiveDate = "2025-01-03", Reason = "Contagem", Batch = "inventário", ExpiresAt = (string?)null };
        Assert.Equal(HttpStatusCode.Created, (await Send(alice, HttpMethod.Post, $"{inventory}/adjustments", adjustIn)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(alice, HttpMethod.Post, $"{inventory}/adjustments", adjustIn)).StatusCode);
        var adjustOut = new { OperationId = Guid.NewGuid(), ProductId = productId, Quantity = -3m, UnitCost = (decimal?)null, EffectiveDate = "2025-01-04", Reason = "Perda", Batch = (string?)null, ExpiresAt = (string?)null };
        var adjustResponses = await Task.WhenAll(Send(alice, HttpMethod.Post, $"{inventory}/adjustments", adjustOut), Send(alice, HttpMethod.Post, $"{inventory}/adjustments", adjustOut));
        Assert.All(adjustResponses, response => Assert.True(response.StatusCode is HttpStatusCode.Created or HttpStatusCode.OK));
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(alice, HttpMethod.Post, $"{inventory}/adjustments", adjustOut with { OperationId = Guid.NewGuid(), Quantity = -10m })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(alice, HttpMethod.Post, $"{inventory}/adjustments", new { OperationId = Guid.NewGuid(), ProductId = productId, Quantity = -1m, UnitCost = (decimal?)null, EffectiveDate = "2025-01-04", Reason = "Contagem antiga", Batch = (string?)null, ExpiresAt = (string?)null, ExpectedBalance = 12m })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(bob, HttpMethod.Post, $"{inventory}/adjustments", adjustOut with { OperationId = Guid.NewGuid() })).StatusCode);
        var inventoryLots = await alice.GetFromJsonAsync<JsonElement>($"{inventory}/lots"); Assert.Equal(9m, inventoryLots.EnumerateArray().Sum(x => x.GetProperty("balance").GetDecimal()));
        receiptHistory = await alice.GetFromJsonAsync<JsonElement>($"{purchasePath}/{purchaseId}/receipts"); var consumedReceiptId = receiptHistory.EnumerateArray().First(x => x.GetProperty("reversal").ValueKind == JsonValueKind.Null).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Conflict, (await Send(alice, HttpMethod.Post, $"{purchasePath}/{purchaseId}/receipts/{consumedReceiptId}/reverse", reverseReceipt with { OperationId = Guid.NewGuid(), EffectiveDate = "2025-01-04" })).StatusCode);
        var inventoryMovements = await alice.GetFromJsonAsync<JsonElement>($"{inventory}/movements"); Assert.Equal(-35m, inventoryMovements.EnumerateArray().Where(x => x.GetProperty("movementType").GetString() == "AdjustmentOut").Sum(x => x.GetProperty("totalCost").GetDecimal()));
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(alice, HttpMethod.Put, $"{catalog}/products/{productId}", product with { Price = 12m, Unit = "kg" })).StatusCode);
        var finished = await Send(alice, HttpMethod.Post, $"{catalog}/products", product with { Sku = "FAB", Name = "Fabricado", Type = "Manufactured", CategoryId = (Guid?)null }); Assert.Equal(HttpStatusCode.Created, finished.StatusCode);
        var finishedId = (await finished.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var production = $"/api/companies/{c1}/production";
        var recipe = new { ProductId = finishedId, Yield = 2m, PlannedLossPercent = 0m, EffectiveDate = "2025-01-01", Components = new[] { new { ProductId = productId, Quantity = 3m, Unit = "unit" } } };
        var recipeResponse = await Send(alice, HttpMethod.Post, $"{production}/recipes", recipe); Assert.Equal(HttpStatusCode.Created, recipeResponse.StatusCode);
        var recipeId = (await recipeResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var cyclic = new { ProductId = finishedId, Yield = 1m, PlannedLossPercent = 0m, EffectiveDate = "2025-01-01", Components = new[] { new { ProductId = finishedId, Quantity = 1m, Unit = "unit" } } };
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(alice, HttpMethod.Post, $"{production}/recipes", cyclic)).StatusCode);
        var draftProduction = new { OperationId = Guid.NewGuid(), RecipeId = recipeId, PlannedQuantity = 2m, OrderDate = "2025-01-04" };
        var draftResult = await Send(alice, HttpMethod.Post, $"{production}/orders", draftProduction); Assert.Equal(HttpStatusCode.Created, draftResult.StatusCode);
        var productionId = (await draftResult.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var recipeEstimate = await alice.GetFromJsonAsync<JsonElement>($"{production}/recipes/{recipeId}/estimate");
        var orderEstimate = await alice.GetFromJsonAsync<JsonElement>($"{production}/orders/{productionId}/estimate");
        Assert.Equal(orderEstimate.GetProperty("totalCost").GetDecimal(), recipeEstimate.GetProperty("totalCost").GetDecimal());
        Assert.Equal(recipeEstimate.GetProperty("totalCost").GetDecimal() / 2m, recipeEstimate.GetProperty("unitCost").GetDecimal());
        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync($"{production}/recipes/{recipeId}/estimate")).StatusCode);
        var complete = new { OperationId = Guid.NewGuid(), Quantity = 2m, EffectiveDate = "2025-01-05", Batch = "fabricado", ExpiresAt = (string?)null, Components = new[] { new { ProductId = productId, Quantity = 3m, Waste = 1m } } };
        var completed = await Send(alice, HttpMethod.Post, $"{production}/orders/{productionId}/complete", complete); Assert.Equal(HttpStatusCode.Created, completed.StatusCode);
        Assert.Equal(40m, (await completed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("totalCost").GetDecimal());
        Assert.Equal(HttpStatusCode.OK, (await Send(alice, HttpMethod.Post, $"{production}/orders/{productionId}/complete", complete)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(alice, HttpMethod.Post, $"{production}/orders/{productionId}/complete", complete with { OperationId = Guid.NewGuid() })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(bob, HttpMethod.Post, $"{production}/orders/{productionId}/complete", complete)).StatusCode);
        using (var productionScope = factory.Services.CreateScope()) { var pdb = productionScope.ServiceProvider.GetRequiredService<AppDbContext>(); Assert.Equal(1m, await pdb.Set<CommerceManager.Api.Production.ProductionConsumption>().Where(x => x.CompanyId == c1).SumAsync(x => x.Waste)); }
        var secondDraft = await Send(alice, HttpMethod.Post, $"{production}/orders", draftProduction with { OperationId = Guid.NewGuid() }); Assert.Equal(HttpStatusCode.Created, secondDraft.StatusCode);
        var secondProductionId = (await secondDraft.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var tooMuch = complete with { OperationId = Guid.NewGuid(), Components = new[] { new { ProductId = productId, Quantity = 500m, Waste = 0m } } };
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(alice, HttpMethod.Post, $"{production}/orders/{secondProductionId}/complete", tooMuch)).StatusCode);
        using (var failureScope = factory.Services.CreateScope())
        {
            var db = failureScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var before = await db.Set<CommerceManager.Api.Inventory.StockMovement>().CountAsync(x => x.CompanyId == c1);
            await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER [test_production_stock_failure] ON [StockMovement] AFTER INSERT AS THROW 51000, 'test failure', 1");
            try { Assert.Equal(HttpStatusCode.InternalServerError, (await Send(alice, HttpMethod.Post, $"{production}/orders/{secondProductionId}/complete", complete with { OperationId = Guid.NewGuid(), Components = new[] { new { ProductId = productId, Quantity = 1m, Waste = 0m } } })).StatusCode); }
            finally { await db.Database.ExecuteSqlRawAsync("DROP TRIGGER [test_production_stock_failure]"); }
            Assert.Equal(before, await db.Set<CommerceManager.Api.Inventory.StockMovement>().CountAsync(x => x.CompanyId == c1));
            Assert.False(await db.Set<CommerceManager.Api.Production.ProductionCompletion>().AnyAsync(x => x.CompanyId == c1 && x.OrderId == secondProductionId));
        }
        var pricing = $"/api/companies/{c1}/pricing/{productId}";
        var pricingPolicy = new { Method = "Automatic", TargetMargin = 25m, FeePercent = 5m, TaxPercent = 5m, MinimumMargin = 20m, CostIncreasePercent = 20m, ExpiryAlertDays = 30 };
        Assert.Equal(HttpStatusCode.NoContent, (await Send(alice, HttpMethod.Put, $"{pricing}/policy", pricingPolicy)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(alice, HttpMethod.Put, $"{pricing}/policy", pricingPolicy with { TargetMargin = 95m })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync(pricing)).StatusCode);
        var priceAnalysis = await alice.GetFromJsonAsync<JsonElement>(pricing); Assert.Equal(15.38m, priceAnalysis.GetProperty("suggestedPrice").GetDecimal());
        Assert.Equal(HttpStatusCode.NoContent, (await Send(alice, HttpMethod.Put, $"{catalog}/products/{productId}", product with { Price = 12m, MinimumStock = 6m, DesiredStock = 10m })).StatusCode);
        var alertPath = $"/api/companies/{c1}/alerts";
        Assert.Equal(HttpStatusCode.NoContent, (await Send(alice, HttpMethod.Post, $"{alertPath}/refresh", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(alice, HttpMethod.Post, $"{alertPath}/refresh", null)).StatusCode);
        var alerts = await alice.GetFromJsonAsync<JsonElement>(alertPath);
        Assert.Single(alerts.EnumerateArray(), x => x.GetProperty("kind").GetString() == "LowStock");
        Assert.Single(alerts.EnumerateArray(), x => x.GetProperty("kind").GetString() == "LowMargin");
        var alertId = alerts.EnumerateArray().First(x => x.GetProperty("kind").GetString() == "LowStock").GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await Send(bob, HttpMethod.Patch, $"{alertPath}/{alertId}/acknowledge", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(alice, HttpMethod.Patch, $"{alertPath}/{alertId}/acknowledge", null)).StatusCode);
        var confirmPrice = new { OperationId = Guid.NewGuid(), Price = 16m, Method = "Automatic", Reason = "Revisão" };
        Assert.Equal(HttpStatusCode.Created, (await Send(alice, HttpMethod.Post, $"{pricing}/price", confirmPrice)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(alice, HttpMethod.Post, $"{pricing}/price", confirmPrice)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(alice, HttpMethod.Post, $"{pricing}/price", confirmPrice with { Price = 17m })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(alice, HttpMethod.Post, $"{alertPath}/refresh", null)).StatusCode);
        var refreshedAlerts = await alice.GetFromJsonAsync<JsonElement>(alertPath); Assert.NotEqual(JsonValueKind.Null, refreshedAlerts.EnumerateArray().Single(x => x.GetProperty("kind").GetString() == "LowMargin").GetProperty("resolvedAt").ValueKind);
        var expiredIn = adjustIn with { OperationId = Guid.NewGuid(), Quantity = 2m, UnitCost = (decimal?)3m, EffectiveDate = "2025-01-06", Batch = "vencido", ExpiresAt = (string?)"2025-01-06" };
        Assert.Equal(HttpStatusCode.Created, (await Send(alice, HttpMethod.Post, $"{inventory}/adjustments", expiredIn)).StatusCode);
        var withExpired = await alice.GetFromJsonAsync<JsonElement>($"{inventory}/lots"); var expiredId = withExpired.EnumerateArray().Single(x => x.GetProperty("batch").GetString() == "vencido").GetProperty("id").GetGuid();
        var disposal = new { OperationId = Guid.NewGuid(), LotId = expiredId, Quantity = 2m, EffectiveDate = "2025-01-07", Reason = "Validade vencida", Kind = "Disposal" };
        Assert.Equal(HttpStatusCode.Created, (await Send(alice, HttpMethod.Post, $"{inventory}/disposals", disposal)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(alice, HttpMethod.Post, $"{inventory}/disposals", disposal)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(alice, HttpMethod.Post, $"{inventory}/disposals", disposal with { OperationId = Guid.NewGuid() })).StatusCode);
        var countWithoutDifference = new { OperationId = Guid.NewGuid(), ProductId = productId, Quantity = 0m, UnitCost = (decimal?)null, EffectiveDate = "2025-01-08", Reason = "Contagem confirmada", Batch = (string?)null, ExpiresAt = (string?)null, ExpectedBalance = 5m };
        Assert.Equal(HttpStatusCode.Created, (await Send(alice, HttpMethod.Post, $"{inventory}/adjustments", countWithoutDifference)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(alice, HttpMethod.Post, $"{inventory}/adjustments", countWithoutDifference)).StatusCode);
        var counts = await alice.GetFromJsonAsync<JsonElement>($"{inventory}/counts"); Assert.Single(counts.EnumerateArray()); Assert.Equal(5m, counts[0].GetProperty("physicalQuantity").GetDecimal());
        var kit = await Send(alice, HttpMethod.Post, $"{catalog}/products", product with { Sku = "KIT", Name = "Kit", Type = "Kit", CategoryId = (Guid?)null }); Assert.Equal(HttpStatusCode.Created, kit.StatusCode);
        var kitId = (await kit.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var kitRecipeRequest = new { ProductId = kitId, Yield = 1m, PlannedLossPercent = 0m, EffectiveDate = "2025-01-01", Components = new[] { new { ProductId = finishedId, Quantity = 2m, Unit = "unit" } }, OperationId = Guid.NewGuid() };
        var kitRecipe = await Send(alice, HttpMethod.Post, $"{production}/recipes", kitRecipeRequest); Assert.Equal(HttpStatusCode.Created, kitRecipe.StatusCode); var kitRecipeId = (await kitRecipe.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await Send(alice, HttpMethod.Post, $"{production}/recipes", kitRecipeRequest)).StatusCode);
        var kitOrderRequest = new { OperationId = Guid.NewGuid(), RecipeId = kitRecipeId, PlannedQuantity = 1m, OrderDate = "2025-01-08" };
        var kitOrder1 = await Send(alice, HttpMethod.Post, $"{production}/orders", kitOrderRequest); var kitOrder2 = await Send(alice, HttpMethod.Post, $"{production}/orders", kitOrderRequest with { OperationId = Guid.NewGuid() });
        var kitOrderId1 = (await kitOrder1.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid(); var kitOrderId2 = (await kitOrder2.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var kitComplete = new { OperationId = Guid.NewGuid(), Quantity = 1m, EffectiveDate = "2025-01-08", Batch = "kit", ExpiresAt = (string?)null, Components = new[] { new { ProductId = finishedId, Quantity = 2m, Waste = 0m } } };
        var concurrentProduction = await Task.WhenAll(Send(alice, HttpMethod.Post, $"{production}/orders/{kitOrderId1}/complete", kitComplete), Send(alice, HttpMethod.Post, $"{production}/orders/{kitOrderId2}/complete", kitComplete with { OperationId = Guid.NewGuid() }));
        Assert.Single(concurrentProduction, r => r.StatusCode == HttpStatusCode.Created); Assert.Single(concurrentProduction, r => r.StatusCode == HttpStatusCode.BadRequest);
        var finalLots = await alice.GetFromJsonAsync<JsonElement>($"{inventory}/lots"); Assert.All(finalLots.EnumerateArray(), x => Assert.True(x.GetProperty("balance").GetDecimal() >= 0));
        Assert.Equal(HttpStatusCode.NoContent, (await Send(alice, HttpMethod.Patch, $"{catalog}/products/{productId}/deactivate", null)).StatusCode);
        var inactiveProduct = await alice.GetFromJsonAsync<JsonElement>($"{catalog}/products/{productId}"); Assert.False(inactiveProduct.GetProperty("active").GetBoolean());
        var path = $"/api/companies/{c1}/partners";
        Assert.Empty((await alice.GetFromJsonAsync<JsonElement>(path)).EnumerateArray());
        var partner = new { PersonType = "Individual", Name = "Ana", DisplayName = "Ana", TaxIdentifier = "529.982.247-25", Email = "ana@example.com", Phone = "123", JoinedAt = "2024-01-01", Notes = "observação" };
        var created = await Send(alice, HttpMethod.Post, path, partner); Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var partnerDraft = draft with { OperationId = Guid.NewGuid(), Lines = new[] { new { ProductId = finishedId, Quantity = 2m, UnitPrice = 10m, Discount = 0m } } };
        var partnerPurchaseResponse = await Send(alice, HttpMethod.Post, purchasePath, partnerDraft); Assert.Equal(HttpStatusCode.Created, partnerPurchaseResponse.StatusCode);
        var partnerPurchaseId = (await partnerPurchaseResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var cashBeforePartner = await alice.GetFromJsonAsync<JsonElement>($"/api/companies/{c1}/expenditures/cash");
        var partnerConfirm = new { OperationId = Guid.NewGuid(), PaymentSource = "Partner", PartnerId = (Guid?)id, ExistingExpenditureId = (Guid?)null };
        var partnerConfirmation = await Send(alice, HttpMethod.Post, $"{purchasePath}/{partnerPurchaseId}/confirm", partnerConfirm); Assert.Equal(HttpStatusCode.Created, partnerConfirmation.StatusCode);
        var partnerExpenseId = (await partnerConfirmation.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("expenditureId").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await Send(alice, HttpMethod.Post, $"{purchasePath}/{partnerPurchaseId}/confirm", partnerConfirm)).StatusCode);
        var cashAfterPartner = await alice.GetFromJsonAsync<JsonElement>($"/api/companies/{c1}/expenditures/cash"); Assert.Equal(cashBeforePartner.GetProperty("balance").GetDecimal(), cashAfterPartner.GetProperty("balance").GetDecimal()); Assert.Equal(25m, cashAfterPartner.GetProperty("pending").GetDecimal());
        var partnerReverse = new { OperationId = Guid.NewGuid(), EffectiveDate = "2025-01-08", Reason = "Cancelamento" };
        Assert.Equal(HttpStatusCode.Conflict, (await Send(alice, HttpMethod.Post, $"/api/companies/{c1}/financial-reversals/expenditure/{partnerExpenseId}", partnerReverse)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Send(alice, HttpMethod.Post, $"{purchasePath}/{partnerPurchaseId}/cancel", partnerReverse)).StatusCode);
        var afterPartnerCancel = await alice.GetFromJsonAsync<JsonElement>($"/api/companies/{c1}/expenditures/cash"); Assert.Equal(0m, afterPartnerCancel.GetProperty("pending").GetDecimal());
        var standalone = new { OperationId = Guid.NewGuid(), PartnerId = (Guid?)id, Amount = 25m, ExpenseDate = "2025-01-01", Description = "Compra anterior", Category = "Estoque e insumos", EconomicNature = "Estoque", PaymentSource = "Partner", Reference = "outro" };
        var standaloneResponse = await Send(alice, HttpMethod.Post, $"/api/companies/{c1}/expenditures", standalone); Assert.Equal(HttpStatusCode.Created, standaloneResponse.StatusCode);
        var standaloneId = (await standaloneResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var linkDraft = await Send(alice, HttpMethod.Post, purchasePath, partnerDraft with { OperationId = Guid.NewGuid() }); Assert.Equal(HttpStatusCode.Created, linkDraft.StatusCode);
        var linkId = (await linkDraft.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var linkedConfirm = partnerConfirm with { OperationId = Guid.NewGuid(), ExistingExpenditureId = (Guid?)standaloneId };
        Assert.Equal(HttpStatusCode.Created, (await Send(alice, HttpMethod.Post, $"{purchasePath}/{linkId}/confirm", linkedConfirm)).StatusCode);
        var duplicateDraft = await Send(alice, HttpMethod.Post, purchasePath, partnerDraft with { OperationId = Guid.NewGuid() }); Assert.Equal(HttpStatusCode.Created, duplicateDraft.StatusCode);
        var duplicateId = (await duplicateDraft.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(alice, HttpMethod.Post, $"{purchasePath}/{duplicateId}/confirm", linkedConfirm with { OperationId = Guid.NewGuid() })).StatusCode);
        var cancelLinked = new { OperationId = Guid.NewGuid(), EffectiveDate = "2025-01-08", Reason = "Vínculo incorreto" };
        Assert.Equal(HttpStatusCode.Created, (await Send(alice, HttpMethod.Post, $"{purchasePath}/{linkId}/cancel", cancelLinked)).StatusCode);
        var standaloneAfterCancel = await alice.GetFromJsonAsync<JsonElement>($"/api/companies/{c1}/expenditures"); Assert.Contains(standaloneAfterCancel.EnumerateArray(), e => e.GetProperty("id").GetGuid() == standaloneId && !e.GetProperty("cancelled").GetBoolean());
        Assert.Equal(HttpStatusCode.Created, (await Send(alice, HttpMethod.Post, $"{purchasePath}/{duplicateId}/confirm", linkedConfirm with { OperationId = Guid.NewGuid() })).StatusCode);
        var cancelDraft = new { OperationId = Guid.NewGuid(), EffectiveDate = "2025-01-08", Reason = "Pedido duplicado" };
        Assert.Equal(HttpStatusCode.Created, (await Send(alice, HttpMethod.Post, $"{purchasePath}/{duplicateId}/cancel", cancelDraft)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(alice, HttpMethod.Post, $"{purchasePath}/{duplicateId}/cancel", cancelDraft)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(alice, HttpMethod.Post, $"{purchasePath}/{duplicateId}/cancel", cancelDraft with { OperationId = Guid.NewGuid() })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(alice, HttpMethod.Post, path, partner)).StatusCode);
        var initial = partner with { Name = "Sócio com capital", TaxIdentifier = (string)null! };
        var operation = Guid.NewGuid();
        var initialRequest = new { initial.PersonType, initial.Name, initial.DisplayName, initial.TaxIdentifier, initial.Email, initial.Phone, initial.JoinedAt, initial.Notes, OperationId = operation, InitialCapital = 2000m, CapitalEffectiveDate = "2024-01-01" };
        var initialResponse = await Send(alice, HttpMethod.Post, path, initialRequest); Assert.Equal(HttpStatusCode.Created, initialResponse.StatusCode);
        var initialId = (await initialResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await Send(alice, HttpMethod.Post, path, initialRequest)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(alice, HttpMethod.Post, path, initialRequest with { InitialCapital = 2500m })).StatusCode);
        using (var verification = factory.Services.CreateScope())
        {
            var db = verification.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(1, await db.Set<CommerceManager.Api.Finance.CapitalContribution>().CountAsync(x => x.CompanyId == c1 && x.PartnerId == initialId));
            Assert.Equal(2000m, await db.Set<CommerceManager.Api.Finance.ContributionCashEntry>().Where(x => x.CompanyId == c1).SumAsync(x => x.Amount));
            await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER [test_partner_cash_failure] ON [ContributionCashEntry] AFTER INSERT AS THROW 51000, 'test failure', 1");
            try
            {
                var failed = initialRequest with { OperationId = Guid.NewGuid(), Name = "Falha transacional" };
                Assert.Equal(HttpStatusCode.BadRequest, (await Send(alice, HttpMethod.Post, path, failed)).StatusCode);
                Assert.False(await db.Set<CommerceManager.Api.BusinessPartner>().AnyAsync(x => x.CompanyId == c1 && x.Name == failed.Name));
            }
            finally { await db.Database.ExecuteSqlRawAsync("DROP TRIGGER [test_partner_cash_failure]"); }
        }
        Assert.Equal(HttpStatusCode.Created, (await Send(alice, HttpMethod.Post, $"/api/companies/{c2}/partners", partner)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Send(alice, HttpMethod.Post, path, partner with { PersonType = "Company", Name = "Empresa sócia", TaxIdentifier = "11222333000181" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(alice, HttpMethod.Post, path, partner with { TaxIdentifier = "11111111111" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync($"{path}/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(bob, HttpMethod.Put, $"{path}/{id}", partner)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await alice.GetAsync($"/api/companies/{c2}/partners/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(alice, HttpMethod.Put, $"{path}/{id}", partner with { Name = "Ana alterada" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(alice, HttpMethod.Patch, $"{path}/{id}/deactivate", new { LeftAt = "2023-01-01", Reason = "teste" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(alice, HttpMethod.Patch, $"{path}/{id}/deactivate", new { LeftAt = "2024-02-01", Reason = "teste" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(alice, HttpMethod.Patch, $"{path}/{id}/reactivate", null)).StatusCode);
        var history = await alice.GetFromJsonAsync<JsonElement>($"{path}/{id}/deactivations");
        Assert.Equal(1, history.GetArrayLength());
        Assert.Equal("2024-02-01", history[0].GetProperty("leftAt").GetString());
        Assert.Equal("teste", history[0].GetProperty("reason").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync($"{path}/{id}/deactivations")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(alice, HttpMethod.Patch, $"{path}/{id}/deactivate", new { LeftAt = "2024-03-01", Reason = "segundo" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(alice, HttpMethod.Patch, $"{path}/{id}/reactivate", null)).StatusCode);
        history = await alice.GetFromJsonAsync<JsonElement>($"{path}/{id}/deactivations");
        Assert.Equal(2, history.GetArrayLength());
        Assert.Contains(history.EnumerateArray(), e => e.GetProperty("reason").GetString() == "teste");
        Assert.Contains(history.EnumerateArray(), e => e.GetProperty("reason").GetString() == "segundo");
        var restored = await alice.GetFromJsonAsync<JsonElement>($"{path}/{id}");
        Assert.Equal("Ana alterada", restored.GetProperty("name").GetString()); Assert.Equal("observação", restored.GetProperty("notes").GetString()); Assert.True(restored.GetProperty("active").GetBoolean());
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await Send(alice, HttpMethod.Delete, $"{path}/{id}", null)).StatusCode);
    }
    [Fact]
    public async Task RealSqlServer_Identity_Companies_AndTenantIsolation()
    {
        var connection = Environment.GetEnvironmentVariable("COMMERCE_TEST_CONNECTION")
            ?? throw new InvalidOperationException("Defina COMMERCE_TEST_CONNECTION para um banco de testes dedicado e vazio.");
        Environment.SetEnvironmentVariable("ConnectionStrings__CommerceManager", connection);
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseEnvironment("Development"));
        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
        using var alice = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        using var bob = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        var suffix = Guid.NewGuid().ToString("N");
        var a = new { Email = $"a-{suffix}@example.com", Password = "Test-Password123!", Name = "Teste", Phone = "11999999999", ConfirmPassword = "Test-Password123!" };
        var b = new { Email = $"b-{suffix}@example.com", Password = "Test-Password123!", Name = "Teste", Phone = "11999999999", ConfirmPassword = "Test-Password123!" };
        Assert.Equal(HttpStatusCode.OK, (await alice.GetAsync("/openapi/v1.json")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await alice.GetAsync("/health/live")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await alice.GetAsync("/health/ready")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(alice, HttpMethod.Post, "/api/auth/register", new { Email = "invÃ¡lido", Password = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Send(alice, HttpMethod.Post, "/api/auth/register", a)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(alice, HttpMethod.Post, "/api/auth/register", a)).StatusCode);
        var login = await Send(alice, HttpMethod.Post, "/api/auth/login", a);
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        var sessionCookie = login.Headers.GetValues("Set-Cookie").Single(x => x.StartsWith(".AspNetCore.Identity.Application="));
        Assert.Contains("httponly", sessionCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", sessionCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", sessionCookie, StringComparison.OrdinalIgnoreCase);
        var details = new { Name = "Empresa A", Currency = "BRL", TimeZone = "America/Sao_Paulo" };
        var first = await Send(alice, HttpMethod.Post, "/api/companies", details);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var id = (await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Created, (await Send(alice, HttpMethod.Post, "/api/companies", details with { Name = "Empresa B" })).StatusCode);
        var list = await alice.GetFromJsonAsync<JsonElement>("/api/companies");
        Assert.Equal(2, list.GetArrayLength());
        Assert.Equal("Owner", list[0].GetProperty("role").GetString());
        Assert.Equal(HttpStatusCode.OK, (await alice.GetAsync($"/api/companies/{id}")).StatusCode);
        var otherId = list.EnumerateArray().Select(x => x.GetProperty("id").GetGuid()).Single(x => x != id);
        Assert.Equal(HttpStatusCode.OK, (await alice.GetAsync($"/api/companies/{otherId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(alice, HttpMethod.Put, $"/api/companies/{id}", details with { Name = "Empresa alterada" })).StatusCode);
        var updated = await alice.GetFromJsonAsync<JsonElement>($"/api/companies/{id}");
        Assert.Equal("Empresa alterada", updated.GetProperty("name").GetString());
        Assert.Equal(HttpStatusCode.Created, (await Send(bob, HttpMethod.Post, "/api/auth/register", b)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(bob, HttpMethod.Post, "/api/auth/login", b)).StatusCode);
        var bobCompanies = await bob.GetFromJsonAsync<JsonElement>("/api/companies");
        Assert.Equal(0, bobCompanies.GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync($"/api/companies/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Send(bob, HttpMethod.Put, $"/api/companies/{id}", details)).StatusCode);
        var unchanged = await alice.GetFromJsonAsync<JsonElement>($"/api/companies/{id}");
        Assert.Equal("Empresa alterada", unchanged.GetProperty("name").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(alice, HttpMethod.Put, $"/api/companies/{id}", details with { Name = " " })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await alice.PostAsJsonAsync("/api/companies", details)).StatusCode);
        using (var auditScope = factory.Services.CreateScope())
        {
            var db = auditScope.ServiceProvider.GetRequiredService<AppDbContext>();
            var actions = await db.AuditLogs.Where(x => x.CompanyId == id).Select(x => x.Action).ToListAsync();
            Assert.Contains("company.created", actions);
            Assert.Contains("company.updated", actions);
            Assert.Equal(2, actions.Count);
        }
        Assert.Equal(HttpStatusCode.NoContent, (await Send(alice, HttpMethod.Post, "/api/auth/logout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await alice.GetAsync("/api/companies")).StatusCode);
        var throttled = false;
        for (var i = 0; i < 12; i++)
        {
            var response = await Send(alice, HttpMethod.Post, "/api/auth/login", a with { Password = "Incorrect-Password123!" });
            if (response.StatusCode == HttpStatusCode.TooManyRequests) { throttled = true; break; }
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
        Assert.True(throttled, "O limite de tentativas de autenticaÃ§Ã£o deve retornar 429.");
    }
    [Fact]
    public async Task LoginLocksAccountAfterRepeatedInvalidPasswords()
    {
        var connection = Environment.GetEnvironmentVariable("COMMERCE_TEST_CONNECTION")
            ?? throw new InvalidOperationException("Defina COMMERCE_TEST_CONNECTION para um banco de testes dedicado.");
        Environment.SetEnvironmentVariable("ConnectionStrings__CommerceManager", connection);
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseEnvironment("Development"));
        var email = $"lockout-{Guid.NewGuid():N}@example.com";
        const string password = "Test-Password123!";
        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            Assert.True((await users.CreateAsync(new AppUser { UserName = email, Email = email }, password)).Succeeded);
        }
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await Send(client, HttpMethod.Post, "/api/auth/login", new { Email = email, Password = "Invalid-Password123!" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(client, HttpMethod.Post, "/api/auth/login", new { Email = email, Password = password })).StatusCode);
        using var check = factory.Services.CreateScope();
        var manager = check.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = await manager.FindByEmailAsync(email);
        Assert.NotNull(user);
        Assert.True(await manager.IsLockedOutAsync(user));
    }
    private static async Task<HttpResponseMessage> Send(HttpClient client, HttpMethod method, string path, object? body)
    {
        var token = (await client.GetFromJsonAsync<JsonElement>("/api/csrf")).GetProperty("token").GetString();
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Add("X-CSRF-TOKEN", token);
        if (body is not null) request.Content = JsonContent.Create(body);
        return await client.SendAsync(request);
    }
}





