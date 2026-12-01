using System.Security.Claims;
using CommerceManager.Api.Data;
using Microsoft.EntityFrameworkCore;
namespace CommerceManager.Api.Catalog;

public sealed class ProductCategory
{
    public Guid Id { get; set; } = Guid.NewGuid(); public Guid CompanyId { get; set; }
    public string Name { get; set; } = ""; public bool Active { get; set; } = true;
}
public sealed class Supplier
{
    public Guid Id { get; set; } = Guid.NewGuid(); public Guid CompanyId { get; set; }
    public string Name { get; set; } = ""; public string? LegalName { get; set; }
    public string? TaxIdentifier { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public string? Notes { get; set; }
    public bool Active { get; set; } = true;
}
public sealed class Product
{
    public Guid Id { get; set; } = Guid.NewGuid(); public Guid CompanyId { get; set; }
    public string Sku { get; set; } = ""; public string Name { get; set; } = ""; public string? Description { get; set; }
    public Guid? CategoryId { get; set; }
    public string Type { get; set; } = ""; public string Unit { get; set; } = ""; public string? Barcode { get; set; }
    public decimal? Price { get; set; }
    public decimal MinimumStock { get; set; }
    public decimal DesiredStock { get; set; }
    public int LeadDays { get; set; }
    public bool TrackExpiry { get; set; }
    public bool Active { get; set; } = true; public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow; public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
public sealed class ProductPriceHistory { public Guid Id { get; set; } = Guid.NewGuid(); public Guid CompanyId { get; set; } public Guid ProductId { get; set; } public decimal? PreviousPrice { get; set; } public decimal? NewPrice { get; set; } public string Method { get; set; } = "Manual"; public string? Reason { get; set; } public DateTimeOffset ChangedAt { get; set; } = DateTimeOffset.UtcNow; public string ChangedBy { get; set; } = ""; }
public sealed record CategoryInput(string Name);
public sealed record SupplierInput(string Name, string? LegalName, string? Email, string? Phone, string? Address, string? Notes, string? TaxIdentifier = null);
public sealed record ProductInput(string Sku, string Name, string? Description, Guid? CategoryId, string Type, string Unit, string? Barcode, decimal? Price, decimal MinimumStock, decimal DesiredStock, int LeadDays, bool TrackExpiry);
public static class CatalogEndpoints
{
    static readonly string[] Types = ["Resale", "Manufactured", "Ingredient", "Packaging", "Kit", "Variable"];
    static readonly string[] Units = ["unit", "ml", "l", "g", "kg"];
    static string? Clean(string? x) => string.IsNullOrWhiteSpace(x) ? null : x.Trim();
    static bool Length(string? x, int n) => (Clean(x)?.Length ?? 0) <= n;
    static bool DecimalValid(decimal x, int scale) => x >= 0 && x <= 999999999999.9999m && decimal.Round(x, scale) == x;
    static async Task<bool> Access(AppDbContext db, ClaimsPrincipal user, Guid company, bool write = false) => await db.UserCompanies.AnyAsync(x => x.CompanyId == company && x.UserId == user.FindFirstValue(ClaimTypes.NameIdentifier) && (!write || x.Role == "Owner" || x.Role == "Admin"));
    static IResult Invalid(string message) => Results.ValidationProblem(new Dictionary<string, string[]> { ["catalog"] = [message] });
    static object ProductDto(Product p) => new { p.Id, p.Sku, p.Name, p.Description, p.CategoryId, p.Type, p.Unit, p.Barcode, p.Price, p.MinimumStock, p.DesiredStock, p.LeadDays, p.TrackExpiry, p.Active, p.CreatedAt, p.UpdatedAt };
    static object CategoryDto(ProductCategory c) => new { c.Id, c.Name, c.Active };
    static object SupplierDto(Supplier s) => new { s.Id, s.Name, s.LegalName, s.TaxIdentifier, s.Email, s.Phone, s.Address, s.Notes, s.Active };
    internal static string? TaxDigits(string? value) => Clean(value) is null ? null : new string(value!.Where(char.IsAsciiDigit).ToArray());
    internal static bool ValidSupplierTax(string? value) { var digits = TaxDigits(value); return digits is null || PartnerEndpoints.ValidTax(value, digits.Length == 11 ? "Individual" : "Company"); }
    static bool Valid(ProductInput p) => !string.IsNullOrWhiteSpace(p.Sku) && p.Sku.Trim().Length <= 64 && !string.IsNullOrWhiteSpace(p.Name) && p.Name.Trim().Length <= 160 && Length(p.Description, 1000) && Length(p.Barcode, 64) && Types.Contains(p.Type) && Units.Contains(p.Unit) && (!p.Price.HasValue || DecimalValid(p.Price.Value, 2)) && DecimalValid(p.MinimumStock, 4) && DecimalValid(p.DesiredStock, 4) && p.LeadDays >= 0 && p.LeadDays <= 36500;
    static void Apply(Product p, ProductInput i) { p.Sku = i.Sku.Trim().ToUpperInvariant(); p.Name = i.Name.Trim(); p.Description = Clean(i.Description); p.CategoryId = i.CategoryId; p.Type = i.Type; p.Unit = i.Unit; p.Barcode = Clean(i.Barcode); p.Price = i.Price; p.MinimumStock = i.MinimumStock; p.DesiredStock = i.DesiredStock; p.LeadDays = i.LeadDays; p.TrackExpiry = i.TrackExpiry; p.UpdatedAt = DateTimeOffset.UtcNow; }
    public static void MapCatalogEndpoints(this WebApplication app)
    {
        var g = app.MapGroup("/api/companies/{companyId:guid}/catalog").RequireAuthorization();
        g.MapGet("/units", async (Guid companyId, ClaimsPrincipal user, AppDbContext db) => !await Access(db, user, companyId) ? Results.NotFound() : Results.Ok(new[] { new { code = "unit", name = "Unidade", dimension = "count" }, new { code = "ml", name = "Mililitro", dimension = "volume" }, new { code = "l", name = "Litro", dimension = "volume" }, new { code = "g", name = "Grama", dimension = "mass" }, new { code = "kg", name = "Quilograma", dimension = "mass" } }));
        g.MapGet("/categories", async (Guid companyId, ClaimsPrincipal user, AppDbContext db) => { if (!await Access(db, user, companyId)) return Results.NotFound(); return Results.Ok((await db.Set<ProductCategory>().Where(x => x.CompanyId == companyId).OrderBy(x => x.Name).ToListAsync()).Select(CategoryDto)); });
        g.MapPost("/categories", async (Guid companyId, CategoryInput input, ClaimsPrincipal user, AppDbContext db) => { if (!await Access(db, user, companyId, true)) return Results.NotFound(); if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > 120) return Invalid("Informe o nome da categoria."); var x = new ProductCategory { CompanyId = companyId, Name = input.Name.Trim() }; db.Add(x); await db.SaveChangesAsync(); return Results.Created($"/api/companies/{companyId}/catalog/categories/{x.Id}", CategoryDto(x)); });
        g.MapGet("/suppliers", async (Guid companyId, ClaimsPrincipal user, AppDbContext db) => { if (!await Access(db, user, companyId)) return Results.NotFound(); return Results.Ok((await db.Set<Supplier>().Where(x => x.CompanyId == companyId).OrderBy(x => x.Name).ToListAsync()).Select(SupplierDto)); });
        g.MapPost("/suppliers", async (Guid companyId, SupplierInput input, ClaimsPrincipal user, AppDbContext db) => { if (!await Access(db, user, companyId, true)) return Results.NotFound(); if (string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > 160 || !Length(input.LegalName, 160) || !ValidSupplierTax(input.TaxIdentifier) || !Length(input.Email, 256) || !Length(input.Phone, 40) || !Length(input.Address, 500) || !Length(input.Notes, 2000) || (Clean(input.Email) is not null && !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(input.Email))) return Invalid("Confira os dados do fornecedor."); var x = new Supplier { CompanyId = companyId, Name = input.Name.Trim(), LegalName = Clean(input.LegalName), TaxIdentifier = TaxDigits(input.TaxIdentifier), Email = Clean(input.Email), Phone = Clean(input.Phone), Address = Clean(input.Address), Notes = Clean(input.Notes) }; db.Add(x); await db.SaveChangesAsync(); return Results.Created($"/api/companies/{companyId}/catalog/suppliers/{x.Id}", SupplierDto(x)); });
        g.MapGet("/products", async (Guid companyId, ClaimsPrincipal user, AppDbContext db) => { if (!await Access(db, user, companyId)) return Results.NotFound(); return Results.Ok((await db.Set<Product>().Where(x => x.CompanyId == companyId).OrderBy(x => x.Name).ToListAsync()).Select(ProductDto)); });
        g.MapGet("/products/{id:guid}", async (Guid companyId, Guid id, ClaimsPrincipal user, AppDbContext db) => { if (!await Access(db, user, companyId)) return Results.NotFound(); var x = await db.Set<Product>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.Id == id); return x is null ? Results.NotFound() : Results.Ok(ProductDto(x)); });
        g.MapPost("/products", async (Guid companyId, ProductInput input, ClaimsPrincipal user, AppDbContext db) => { if (!await Access(db, user, companyId, true)) return Results.NotFound(); if (!Valid(input)) return Invalid("Confira os dados do produto."); if (input.CategoryId.HasValue && !await db.Set<ProductCategory>().AnyAsync(x => x.CompanyId == companyId && x.Id == input.CategoryId && x.Active)) return Invalid("Categoria inválida."); var x = new Product { CompanyId = companyId }; Apply(x, input); if (await db.Set<Product>().AnyAsync(p => p.CompanyId == companyId && p.Sku == x.Sku)) return Invalid("SKU já cadastrado nesta empresa."); db.Add(x); if (x.Price.HasValue) db.Add(new ProductPriceHistory { CompanyId = companyId, ProductId = x.Id, NewPrice = x.Price, ChangedBy = user.FindFirstValue(ClaimTypes.NameIdentifier)! }); try { await db.SaveChangesAsync(); } catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 }) { return Invalid("SKU já cadastrado nesta empresa."); } return Results.Created($"/api/companies/{companyId}/catalog/products/{x.Id}", ProductDto(x)); });
        g.MapPut("/products/{id:guid}", async (Guid companyId, Guid id, ProductInput input, ClaimsPrincipal user, AppDbContext db) => { if (!await Access(db, user, companyId, true)) return Results.NotFound(); await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted); await CommerceManager.Api.Finance.ReversalEndpoints.Lock(db, companyId); var x = await db.Set<Product>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.Id == id); if (x is null) return Results.NotFound(); if (!Valid(input)) return Invalid("Confira os dados do produto."); if (input.CategoryId.HasValue && input.CategoryId != x.CategoryId && !await db.Set<ProductCategory>().AnyAsync(c => c.CompanyId == companyId && c.Id == input.CategoryId && c.Active)) return Invalid("Categoria inválida."); if (x.Unit != input.Unit && await db.Set<CommerceManager.Api.Inventory.InventoryLot>().AnyAsync(l => l.CompanyId == companyId && l.ProductId == id)) return Invalid("A unidade não pode ser alterada após registro de estoque."); var oldPrice = x.Price; Apply(x, input); if (await db.Set<Product>().AnyAsync(p => p.CompanyId == companyId && p.Id != id && p.Sku == x.Sku)) return Invalid("SKU já cadastrado nesta empresa."); if (oldPrice != x.Price) db.Add(new ProductPriceHistory { CompanyId = companyId, ProductId = x.Id, PreviousPrice = oldPrice, NewPrice = x.Price, ChangedBy = user.FindFirstValue(ClaimTypes.NameIdentifier)! }); try { await db.SaveChangesAsync(); await tx.CommitAsync(); } catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 }) { return Invalid("SKU já cadastrado nesta empresa."); } return Results.NoContent(); });
        g.MapGet("/products/{id:guid}/prices", async (Guid companyId, Guid id, ClaimsPrincipal user, AppDbContext db) => { if (!await Access(db, user, companyId) || !await db.Set<Product>().AnyAsync(x => x.CompanyId == companyId && x.Id == id)) return Results.NotFound(); return Results.Ok(await db.Set<ProductPriceHistory>().Where(x => x.CompanyId == companyId && x.ProductId == id).OrderByDescending(x => x.ChangedAt).Select(x => new { x.PreviousPrice, x.NewPrice, x.Method, x.Reason, x.ChangedAt, x.ChangedBy }).ToListAsync()); });
        g.MapPatch("/products/{id:guid}/deactivate", async (Guid companyId, Guid id, ClaimsPrincipal user, AppDbContext db) => { if (!await Access(db, user, companyId, true)) return Results.NotFound(); var x = await db.Set<Product>().SingleOrDefaultAsync(x => x.CompanyId == companyId && x.Id == id); if (x is null) return Results.NotFound(); x.Active = false; x.UpdatedAt = DateTimeOffset.UtcNow; await db.SaveChangesAsync(); return Results.NoContent(); });
    }
}
