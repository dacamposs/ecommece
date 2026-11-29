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
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(alice, HttpMethod.Post, "/api/auth/register", new { Email = "inválido", Password = "x" })).StatusCode);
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
        Assert.True(throttled, "O limite de tentativas de autenticação deve retornar 429.");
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





