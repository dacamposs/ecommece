using System.Data;
using System.Security.Claims;
using CommerceManager.Api.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace CommerceManager.Api;

public sealed record AccountCompany(Guid Id, string Name, int OtherUsers);
public sealed record DeleteAccountRequest(AccountCompany[] Companies);

public static class AccountDeletion
{
    public static void MapAccountDeletion(this WebApplication app)
    {
        app.MapGet("/api/me/deletion-preview", async (ClaimsPrincipal principal, AppDbContext db) =>
            Results.Ok(await Preview(db, principal.FindFirstValue(ClaimTypes.NameIdentifier)!))).RequireAuthorization();

        app.MapDelete("/api/me", async ([FromBody] DeleteAccountRequest input, ClaimsPrincipal principal, AppDbContext db, UserManager<AppUser> users, SignInManager<AppUser> signIn) =>
        {
            var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier)!;
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var user = await users.FindByIdAsync(userId);
            if (user is null) return Results.Unauthorized();
            var companies = await Preview(db, userId);
            if (input.Companies is null || !companies.OrderBy(x => x.Id).SequenceEqual(input.Companies.OrderBy(x => x.Id)))
                return Results.Conflict(new { title = "As empresas afetadas mudaram. Revise a confirmação antes de continuar." });

            foreach (var company in companies)
                await DeleteCompany(db, company.Id);

            // Preserve business records in companies with another owner, but remove the account identifier.
            foreach (var entity in db.Model.GetEntityTypes().Where(e => e.FindProperty("CompanyId") != null && e.ClrType != typeof(UserCompany) && e.ClrType != typeof(AuditLog)))
            {
                var table = entity.GetTableName();
                if (table is null) continue;
                var store = StoreObjectIdentifier.Table(table, entity.GetSchema());
                foreach (var property in entity.GetProperties().Where(p => p.ClrType == typeof(string) && p.Name is "CreatedBy" or "UpdatedBy" or "ChangedBy" or "AcknowledgedBy"))
                {
                    var column = property.GetColumnName(store)!;
                    var replacement = property.IsNullable ? "NULL" : "N''";
                    // Identifiers come from EF metadata and are quoted; the user ID is a parameter.
#pragma warning disable EF1002
                    await db.Database.ExecuteSqlRawAsync($"UPDATE {Quote(entity.GetSchema() ?? "dbo")}.{Quote(table)} SET {Quote(column)} = {replacement} WHERE {Quote(column)} = {{0}}", userId);
#pragma warning restore EF1002
                }
            }
            await db.AuditLogs.Where(x => x.UserId == userId).ExecuteDeleteAsync();
            await db.UserCompanies.Where(x => x.UserId == userId).ExecuteDeleteAsync();
            var result = await users.DeleteAsync(user);
            if (!result.Succeeded) throw new InvalidOperationException("Não foi possível excluir a conta.");
            await transaction.CommitAsync();
            await signIn.SignOutAsync();
            return Results.NoContent();
        }).RequireAuthorization();
    }

    private static Task<List<AccountCompany>> Preview(AppDbContext db, string userId) =>
        db.UserCompanies.Where(x => x.UserId == userId && x.Role == "Owner" &&
            !db.UserCompanies.Any(other => other.CompanyId == x.CompanyId && other.Role == "Owner" && other.UserId != userId))
        .Select(x => new AccountCompany(x.CompanyId, x.Company.Name,
            db.UserCompanies.Count(other => other.CompanyId == x.CompanyId && other.UserId != userId)))
        .ToListAsync();

    private static string Quote(string identifier) => "[" + identifier.Replace("]", "]]") + "]";

    private static async Task DeleteCompany(AppDbContext db, Guid companyId)
    {
        // Delete dependants before principals according to the actual EF model, including tables
        // that do not have a direct foreign key to Company but still carry CompanyId.
        foreach (var entity in CompanyDeletionOrder(db.Model))
        {
            var table = entity.GetTableName()!;
            var store = StoreObjectIdentifier.Table(table, entity.GetSchema());
            var column = entity.FindProperty("CompanyId")!.GetColumnName(store)!;
            // Table and column names come only from EF metadata and are quoted; the ID is a parameter.
#pragma warning disable EF1002
            await db.Database.ExecuteSqlRawAsync($"DELETE FROM {Quote(entity.GetSchema() ?? "dbo")}.{Quote(table)} WHERE {Quote(column)} = {{0}}", companyId);
#pragma warning restore EF1002
        }
        await db.Companies.Where(x => x.Id == companyId).ExecuteDeleteAsync();
    }
    public static IReadOnlyList<IEntityType> CompanyDeletionOrder(IModel model)
    {
        var remaining = model.GetEntityTypes().Where(e => e.FindProperty("CompanyId") != null && e.GetTableName() != null).ToHashSet();
        var ordered = new List<IEntityType>();
        while (remaining.Count > 0)
        {
            var ready = remaining.Where(e => !remaining.Any(other => other != e && other.GetForeignKeys().Any(fk => fk.PrincipalEntityType == e))).ToList();
            if (ready.Count == 0) throw new InvalidOperationException("Não foi possível ordenar os dados da empresa para exclusão.");
            foreach (var entity in ready) { ordered.Add(entity); remaining.Remove(entity); }
        }
        return ordered;
    }

}
