using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Threading.RateLimiting;
using CommerceManager.Api.Data;
using CommerceManager.Api;
using CommerceManager.Api.Finance;
using CommerceManager.Api.Catalog;
using CommerceManager.Api.Purchasing;
using CommerceManager.Api.Inventory;
using CommerceManager.Api.Production;
using CommerceManager.Api.Pricing;
using CommerceManager.Api.Alerts;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var connection = builder.Configuration.GetConnectionString("CommerceManager");
if (builder.Environment.IsDevelopment() && (string.IsNullOrWhiteSpace(connection) || Environment.GetEnvironmentVariable("COMMERCE_DEBUG_LOCAL") == "1"))
{
    // The debugger prepares this ignored file from the local Compose settings.
    var debugSettings = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "..", "..", "..", ".vscode", "connection.local.json"));
    connection = new ConfigurationBuilder().AddJsonFile(debugSettings, optional: true).Build().GetConnectionString("CommerceManager");
}
if (string.IsNullOrWhiteSpace(connection))
    throw new InvalidOperationException("Configure ConnectionStrings:CommerceManager ou execute a preparaÃ§Ã£o do debug descrita no README.");
builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlServer(connection));
builder.Services.AddIdentityCore<AppUser>(o =>
{
    o.User.RequireUniqueEmail = true;
    o.Password.RequiredLength = 12;
    o.Lockout.MaxFailedAccessAttempts = 5;
    o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    o.Lockout.AllowedForNewUsers = true;
}).AddEntityFrameworkStores<AppDbContext>().AddSignInManager();
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
builder.Services.ConfigureApplicationCookie(o =>
{
    o.Cookie.HttpOnly = true;
    o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    o.Cookie.SameSite = SameSiteMode.Strict;
    o.ExpireTimeSpan = TimeSpan.FromHours(8);
    o.SlidingExpiration = true;
    o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; };
    o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = 403; return Task.CompletedTask; };
});
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.Zero);
builder.Services.AddAuthorization();
builder.Services.AddAntiforgery(o => { o.HeaderName = "X-CSRF-TOKEN"; o.Cookie.SecurePolicy = CookieSecurePolicy.Always; o.Cookie.SameSite = SameSiteMode.Strict; });
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429; o.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(
    context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
var app = builder.Build();
app.UseExceptionHandler();
app.UseHttpsRedirection();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.Use(async (context, next) =>
{
    if (HttpMethods.IsPost(context.Request.Method) || HttpMethods.IsPut(context.Request.Method) || HttpMethods.IsPatch(context.Request.Method) || HttpMethods.IsDelete(context.Request.Method))
    {
        try { await context.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context); }
        catch (AntiforgeryValidationException) { context.Response.StatusCode = 400; await context.Response.WriteAsJsonAsync(new { title = "Token de seguranÃ§a invÃ¡lido." }); return; }
    }
    await next();
});
if (app.Environment.IsDevelopment()) app.MapOpenApi();
app.MapHealthChecks("/health/live");
app.MapGet("/health/ready", async (AppDbContext db) => await db.Database.CanConnectAsync() ? Results.Ok(new { status = "ok" }) : Results.StatusCode(503));
app.MapGet("/api/csrf", (HttpContext http, IAntiforgery csrf) => Results.Ok(new { token = csrf.GetAndStoreTokens(http).RequestToken }));
var auth = app.MapGroup("/api/auth").RequireRateLimiting("auth");
auth.MapPost("/register", async (Registration input, UserManager<AppUser> users) =>
{
    if (!Valid(new Credentials(input.Email, input.Password)) || string.IsNullOrWhiteSpace(input.Name) || input.Name.Trim().Length > 160 || !ValidPhone(input.Phone) || input.ConfirmPassword != input.Password)
        return Results.ValidationProblem(new Dictionary<string, string[]> { ["registration"] = ["Confira nome, e-mail, celular e confirma\u00e7\u00e3o de senha. A senha deve ter entre 12 e 128 caracteres."] });
    var user = new AppUser { UserName = input.Email.Trim(), Email = input.Email.Trim(), FullName = input.Name.Trim(), PhoneNumber = input.Phone.Trim() };
    var result = await users.CreateAsync(user, input.Password);
    return result.Succeeded ? Results.StatusCode(201) : Results.ValidationProblem(new Dictionary<string, string[]> { ["credentials"] = ["NÃ£o foi possÃ­vel cadastrar. Verifique se o e-mail jÃ¡ estÃ¡ em uso e se a senha atende Ã  polÃ­tica informada."] });
});
auth.MapPost("/login", async (Credentials input, UserManager<AppUser> users, SignInManager<AppUser> signIn) =>
{
    if (!Valid(input)) return Results.BadRequest(new { title = "Credenciais invÃ¡lidas." });
    var user = await users.FindByEmailAsync(input.Email.Trim());
    if (user is null) return Results.Unauthorized();
    var result = await signIn.PasswordSignInAsync(user, input.Password, false, lockoutOnFailure: true);
    return result.Succeeded ? Results.NoContent() : Results.Unauthorized();
});
auth.MapPost("/logout", async (SignInManager<AppUser> signIn) => { await signIn.SignOutAsync(); return Results.NoContent(); }).RequireAuthorization();
app.MapGet("/api/me", (ClaimsPrincipal principal) => Results.Ok(new { email = principal.Identity?.Name })).RequireAuthorization();
var companies = app.MapGroup("/api/companies").RequireAuthorization();
companies.MapGet("/", async (ClaimsPrincipal principal, AppDbContext db) =>
{
    var id = principal.FindFirstValue(ClaimTypes.NameIdentifier)!;
    return Results.Ok(await db.UserCompanies.Where(x => x.UserId == id).Select(x => new { x.Company.Id, x.Company.Name, x.Role }).ToListAsync());
});
companies.MapPost("/", async (CompanyInput input, ClaimsPrincipal principal, AppDbContext db) =>
{
    if (!ValidCompany(input)) return Results.ValidationProblem(new Dictionary<string, string[]> { ["company"] = ["Informe nome, moeda de trÃªs letras e fuso horÃ¡rio vÃ¡lido."] });
    var companyToday = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById(input.TimeZone.Trim())).DateTime);
    if (input.Partners is { Count: > 50 } || (input.Partners?.Any(p => p is null || (p.PersonType != "Individual" && p.PersonType != "Company") || string.IsNullOrWhiteSpace(p.Name) || p.Name.Trim().Length > 160 || p.JoinedAt == default || p.JoinedAt > companyToday || p.InitialCapital < 0 || (p.InitialCapital > 0 && (!FinancialCalculations.IsValidAmount(p.InitialCapital) || p.CapitalEffectiveDate is null || p.CapitalEffectiveDate < p.JoinedAt))) ?? false))
        return Results.ValidationProblem(new Dictionary<string, string[]> { ["partners"] = ["Confira os dados dos s\u00f3cios e do capital inicial."] });
    var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier)!;
    var company = new Company { Name = input.Name.Trim(), Settings = new CompanySettings { Currency = input.Currency.Trim().ToUpperInvariant(), TimeZone = input.TimeZone.Trim() } };
    db.Companies.Add(company);
    db.UserCompanies.Add(new UserCompany { UserId = userId, Company = company, Role = "Owner" });
    db.AuditLogs.Add(new AuditLog { UserId = userId, Company = company, Action = "company.created" });
    foreach (var item in input.Partners ?? [])
    {
        var partner = new BusinessPartner { CompanyId = company.Id, Name = item.Name.Trim(), PersonType = item.PersonType, JoinedAt = item.JoinedAt };
        db.Add(partner);
        if (item.InitialCapital > 0)
        {
            var contribution = new CapitalContribution { CompanyId = company.Id, PartnerId = partner.Id, OperationId = Guid.NewGuid(), Amount = item.InitialCapital, EffectiveDate = item.CapitalEffectiveDate!.Value, Description = "Capital inicial integralizado", CreatedBy = userId };
            db.Add(contribution);
            db.Add(new ContributionCashEntry { CompanyId = company.Id, ContributionId = contribution.Id, Amount = contribution.Amount, EffectiveDate = contribution.EffectiveDate, CreatedBy = userId });
        }
    }
    await db.SaveChangesAsync();
    return Results.Created($"/api/companies/{company.Id}", new { company.Id, company.Name });
});
companies.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal principal, AppDbContext db) =>
{
    var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier)!;
    var company = await db.UserCompanies.Where(x => x.UserId == userId && x.CompanyId == id)
        .Select(x => new { x.Company.Id, x.Company.Name, x.Company.Settings.Currency, x.Company.Settings.TimeZone, x.Role }).SingleOrDefaultAsync();
    return company is null ? Results.NotFound() : Results.Ok(company);
});
companies.MapPut("/{id:guid}", async (Guid id, CompanyInput input, ClaimsPrincipal principal, AppDbContext db) =>
{
    if (!ValidCompany(input)) return Results.ValidationProblem(new Dictionary<string, string[]> { ["company"] = ["Informe nome, moeda de trÃªs letras e fuso horÃ¡rio vÃ¡lido."] });
    var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier)!;
    var membership = await db.UserCompanies.Include(x => x.Company).ThenInclude(x => x.Settings)
        .SingleOrDefaultAsync(x => x.UserId == userId && x.CompanyId == id && (x.Role == "Owner" || x.Role == "Admin"));
    if (membership is null) return Results.NotFound();
    membership.Company.Name = input.Name.Trim();
    membership.Company.Settings.Currency = input.Currency.Trim().ToUpperInvariant();
    membership.Company.Settings.TimeZone = input.TimeZone.Trim();
    db.AuditLogs.Add(new AuditLog { UserId = userId, CompanyId = id, Action = "company.updated" });
    await db.SaveChangesAsync();
    return Results.NoContent();
});
app.MapAccountDeletion();
app.MapPartnerEndpoints();
app.MapContributionEndpoints();
app.MapExpenditureEndpoints();
app.MapReversalEndpoints();
app.MapOpeningEndpoints();
app.MapCatalogEndpoints();
app.MapCatalogMaintenance();
app.MapPurchaseEndpoints();
app.MapPurchaseFinanceEndpoints();
app.MapPurchaseCancellationEndpoints();
app.MapReceiptEndpoints();
app.MapReceiptReversalEndpoints();
app.MapInventoryAdjustmentEndpoints();
app.MapProductionEndpoints();
app.MapPricingEndpoints();
app.MapAlertEndpoints();
app.Run();

static bool Valid(Credentials x) => x.Email is not null && x.Email.Length <= 256 && new EmailAddressAttribute().IsValid(x.Email) && x.Password is { Length: >= 12 and <= 128 };
static bool ValidPhone(string? phone) => !string.IsNullOrWhiteSpace(phone) && phone.Length <= 32 && phone.All(c => char.IsAsciiDigit(c) || " +()-".Contains(c)) && phone.Count(char.IsAsciiDigit) is >= 10 and <= 15;
static bool ValidCompany(CompanyInput x)
{
    if (string.IsNullOrWhiteSpace(x.Name) || x.Name.Trim().Length > 160 || x.Currency is null || x.Currency.Trim().Length != 3 || !x.Currency.Trim().All(char.IsAsciiLetter) || string.IsNullOrWhiteSpace(x.TimeZone) || x.TimeZone.Trim().Length > 100) return false;
    try { _ = TimeZoneInfo.FindSystemTimeZoneById(x.TimeZone.Trim()); return true; } catch (TimeZoneNotFoundException) { return false; } catch (InvalidTimeZoneException) { return false; }
}
public sealed record Credentials(string Email, string Password);
public sealed record Registration(string Name, string Email, string Phone, string Password, string ConfirmPassword);
public sealed record CompanyInput(string Name, string Currency, string TimeZone, List<InitialPartnerInput>? Partners = null);
public sealed record InitialPartnerInput(string Name, DateOnly JoinedAt, decimal InitialCapital, DateOnly? CapitalEffectiveDate, string PersonType = "Individual");
public partial class Program;




