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
    public async Task Contributions_AreAtomicIdempotentAndTenantIsolated()
    {
        var connection = Environment.GetEnvironmentVariable("COMMERCE_TEST_CONNECTION") ?? throw new InvalidOperationException("Defina COMMERCE_TEST_CONNECTION para banco de testes dedicado.");
        Environment.SetEnvironmentVariable("ConnectionStrings__CommerceManager", connection);
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseEnvironment("Development"));
        using (var scope = factory.Services.CreateScope()) await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        using var outsider = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        var a = new { Email = $"contribution-{Guid.NewGuid():N}@example.com", Password = "Test-Password123!" };
        var b = new { Email = $"outside-{Guid.NewGuid():N}@example.com", Password = "Test-Password123!" };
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
        await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(async () => await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO [FinancialReversal] ([Id],[CompanyId],[OperationId],[SourceType],[SourceId],[Amount],[EffectiveDate],[Reason],[CreatedBy],[CreatedAt]) VALUES ({maliciousId},{c2},{maliciousOperation},{"contribution"},{id},{2000m},{new DateOnly(2025,3,1)},{"inválido"},{"teste"},{timestamp})"));
        maliciousId = Guid.NewGuid(); maliciousOperation = Guid.NewGuid();
        await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(async () => await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO [FinancialReversal] ([Id],[CompanyId],[OperationId],[SourceType],[SourceId],[Amount],[EffectiveDate],[Reason],[CreatedBy],[CreatedAt]) VALUES ({maliciousId},{c1},{maliciousOperation},{"invalid"},{id},{2000m},{new DateOnly(2025,3,1)},{"inválido"},{"teste"},{timestamp})"));
        maliciousId = Guid.NewGuid(); maliciousOperation = Guid.NewGuid(); var nonexistent = Guid.NewGuid();
        await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(async () => await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO [FinancialReversal] ([Id],[CompanyId],[OperationId],[SourceType],[SourceId],[Amount],[EffectiveDate],[Reason],[CreatedBy],[CreatedAt]) VALUES ({maliciousId},{c1},{maliciousOperation},{"contribution"},{nonexistent},{2000m},{new DateOnly(2025,3,1)},{"inválido"},{"teste"},{timestamp})"));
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
        var a = new { Email = $"partner-a-{Guid.NewGuid():N}@example.com", Password = "Test-Password123!" };
        var b = new { Email = $"partner-b-{Guid.NewGuid():N}@example.com", Password = "Test-Password123!" };
        Assert.Equal(HttpStatusCode.Created, (await Send(alice, HttpMethod.Post, "/api/auth/register", a)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(alice, HttpMethod.Post, "/api/auth/login", a)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Send(bob, HttpMethod.Post, "/api/auth/register", b)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(bob, HttpMethod.Post, "/api/auth/login", b)).StatusCode);
        var company = new { Name = "Empresa", Currency = "BRL", TimeZone = "America/Sao_Paulo" };
        var c1 = (await (await Send(alice, HttpMethod.Post, "/api/companies", company)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var c2 = (await (await Send(alice, HttpMethod.Post, "/api/companies", company)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var path = $"/api/companies/{c1}/partners";
        Assert.Empty((await alice.GetFromJsonAsync<JsonElement>(path)).EnumerateArray());
        var partner = new { PersonType = "Individual", Name = "Ana", DisplayName = "Ana", TaxIdentifier = "529.982.247-25", Email = "ana@example.com", Phone = "123", JoinedAt = "2024-01-01", Notes = "observação" };
        var created = await Send(alice, HttpMethod.Post, path, partner); Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(alice, HttpMethod.Post, path, partner)).StatusCode);
        var initial = partner with { Name = "Sócio com capital", TaxIdentifier = (string)null! };
        var operation = Guid.NewGuid();
        var initialRequest = new { initial.PersonType, initial.Name, initial.DisplayName, initial.TaxIdentifier, initial.Email, initial.Phone, initial.JoinedAt, initial.Notes, OperationId = operation, InitialCapital = 2000m, CapitalEffectiveDate = "2024-01-01" };
        var initialResponse = await Send(alice, HttpMethod.Post, path, initialRequest); Assert.Equal(HttpStatusCode.Created, initialResponse.StatusCode);
        var initialId = (await initialResponse.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await Send(alice, HttpMethod.Post, path, initialRequest)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(alice, HttpMethod.Post, path, initialRequest with { InitialCapital = 2500m })).StatusCode);
        using (var verification = factory.Services.CreateScope()) {
            var db = verification.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(1, await db.Set<CommerceManager.Api.Finance.CapitalContribution>().CountAsync(x => x.CompanyId == c1 && x.PartnerId == initialId));
            Assert.Equal(2000m, await db.Set<CommerceManager.Api.Finance.ContributionCashEntry>().Where(x => x.CompanyId == c1).SumAsync(x => x.Amount));
            await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER [test_partner_cash_failure] ON [ContributionCashEntry] AFTER INSERT AS THROW 51000, 'test failure', 1");
            try {
                var failed = initialRequest with { OperationId = Guid.NewGuid(), Name = "Falha transacional" };
                Assert.Equal(HttpStatusCode.BadRequest, (await Send(alice, HttpMethod.Post, path, failed)).StatusCode);
                Assert.False(await db.Set<CommerceManager.Api.BusinessPartner>().AnyAsync(x => x.CompanyId == c1 && x.Name == failed.Name));
            } finally { await db.Database.ExecuteSqlRawAsync("DROP TRIGGER [test_partner_cash_failure]"); }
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
        var a = new { Email = $"a-{suffix}@example.com", Password = "Test-Password123!" };
        var b = new { Email = $"b-{suffix}@example.com", Password = "Test-Password123!" };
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





