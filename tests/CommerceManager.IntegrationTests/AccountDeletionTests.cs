using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CommerceManager.Api;
using CommerceManager.Api.Catalog;
using CommerceManager.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CommerceManager.IntegrationTests;

public class AccountDeletionTests
{
    [Fact]
    public async Task RegistrationValidatesConfirmationAndStoresNameAndPhone()
    {
        var connection = Environment.GetEnvironmentVariable("COMMERCE_TEST_CONNECTION") ?? throw new InvalidOperationException("Defina COMMERCE_TEST_CONNECTION para banco de testes dedicado.");
        Environment.SetEnvironmentVariable("ConnectionStrings__CommerceManager", connection);
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseEnvironment("Development"));
        using (var scope = factory.Services.CreateScope()) await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        var registration = new { Name = "Maria Silva", Email = $"registration-{Guid.NewGuid():N}@example.com", Phone = "11999999999", Password = "Test-Password123!", ConfirmPassword = "Wrong-Password123!" };
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(client, HttpMethod.Post, "/api/auth/register", registration)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Send(client, HttpMethod.Post, "/api/auth/register", registration with { ConfirmPassword = registration.Password })).StatusCode);
        using var check = factory.Services.CreateScope();
        var user = await check.ServiceProvider.GetRequiredService<AppDbContext>().Users.SingleAsync(x => x.Email == registration.Email);
        Assert.Equal(registration.Name, user.FullName);
        Assert.Equal(registration.Phone, user.PhoneNumber);
    }

    [Fact]
    public void CompanyDeletionOrderCoversEveryCompanyTableAndItsDependencies()
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer("Server=localhost;Database=Unused;Trusted_Connection=True;TrustServerCertificate=True").Options);
        var ordered = AccountDeletion.CompanyDeletionOrder(db.Model);
        Assert.Equal(db.Model.GetEntityTypes().Count(e => e.FindProperty("CompanyId") != null && e.GetTableName() != null), ordered.Count);
        var positions = ordered.Select((entity, index) => (entity, index)).ToDictionary(x => x.entity, x => x.index);
        foreach (var entity in ordered)
            foreach (var fk in entity.GetForeignKeys().Where(fk => fk.PrincipalEntityType != entity && positions.ContainsKey(fk.PrincipalEntityType)))
                Assert.True(positions[entity] < positions[fk.PrincipalEntityType]);
    }

    [Fact]
    public async Task DeletesSoleOwnerCompanyAndPreservesOtherOwnerCompany()
    {
        var connection = Environment.GetEnvironmentVariable("COMMERCE_TEST_CONNECTION") ?? throw new InvalidOperationException("Defina COMMERCE_TEST_CONNECTION para banco de testes dedicado.");
        Environment.SetEnvironmentVariable("ConnectionStrings__CommerceManager", connection);
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseEnvironment("Development"));
        using (var scope = factory.Services.CreateScope()) await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = true });
        var credentials = new { Email = $"delete-{Guid.NewGuid():N}@example.com", Password = "Test-Password123!", Name = "Teste", Phone = "11999999999", ConfirmPassword = "Test-Password123!" };
        Assert.Equal(HttpStatusCode.Created, (await Send(client, HttpMethod.Post, "/api/auth/register", credentials)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(client, HttpMethod.Post, "/api/auth/login", credentials)).StatusCode);
        Guid soleId, sharedId; string userId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            userId = (await db.Users.SingleAsync(x => x.Email == credentials.Email)).Id;
            var other = new AppUser { UserName = Guid.NewGuid().ToString(), Email = $"other-{Guid.NewGuid():N}@example.com" };
            var sole = new Company { Name = "Empresa exclusiva" }; var shared = new Company { Name = "Empresa compartilhada" };
            db.Users.Add(other); db.Companies.AddRange(sole, shared);
            db.UserCompanies.AddRange(new UserCompany { UserId = userId, Company = sole, Role = "Owner" }, new UserCompany { UserId = other.Id, User = other, Company = sole, Role = "Admin" }, new UserCompany { UserId = userId, Company = shared, Role = "Owner" }, new UserCompany { UserId = other.Id, User = other, Company = shared, Role = "Owner" });
            var product = new Product { CompanyId = sole.Id, Name = "Produto", Sku = "SKU", Unit = "unit", Type = "Resale" };
            db.Add(product); db.Add(new ProductPriceHistory { CompanyId = sole.Id, ProductId = product.Id, ChangedBy = userId });
            db.Add(new Product { CompanyId = shared.Id, Name = "Preservado", Sku = "SKU", Unit = "unit", Type = "Resale" });
            await db.SaveChangesAsync(); soleId = sole.Id; sharedId = shared.Id;
        }
        var preview = await client.GetFromJsonAsync<AccountCompany[]>("/api/me/deletion-preview");
        Assert.NotNull(preview); var affected = Assert.Single(preview); Assert.Equal(soleId, affected.Id); Assert.Equal(1, affected.OtherUsers);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(client, HttpMethod.Delete, "/api/me", new { Companies = Array.Empty<AccountCompany>() })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await Send(client, HttpMethod.Delete, "/api/me", new { Companies = preview })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/me")).StatusCode);
        using var check = factory.Services.CreateScope(); var result = check.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await result.Users.AnyAsync(x => x.Id == userId));
        Assert.False(await result.Companies.AnyAsync(x => x.Id == soleId));
        Assert.False(await result.Set<Product>().AnyAsync(x => x.CompanyId == soleId));
        Assert.False(await result.UserCompanies.AnyAsync(x => x.CompanyId == soleId));
        Assert.True(await result.Companies.AnyAsync(x => x.Id == sharedId));
        Assert.True(await result.Set<Product>().AnyAsync(x => x.CompanyId == sharedId));
    }
    private static async Task<HttpResponseMessage> Send(HttpClient client, HttpMethod method, string path, object body)
    {
        var csrf = await client.GetFromJsonAsync<JsonElement>("/api/csrf");
        using var request = new HttpRequestMessage(method, path) { Content = JsonContent.Create(body) };
        request.Headers.Add("X-CSRF-TOKEN", csrf.GetProperty("token").GetString());
        return await client.SendAsync(request);
    }
}

