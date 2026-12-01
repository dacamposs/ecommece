using CommerceManager.Api.Data;
using CommerceManager.Api.Finance;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace CommerceManager.IntegrationTests;

public class UpgradeTests
{
    [Fact]
    public async Task UpgradingFromFoundationPreservesExistingContributions()
    {
        if (Environment.GetEnvironmentVariable("COMMERCE_TEST_DISPOSABLE_SERVER") != "1")
            throw new InvalidOperationException("O teste de migração exige um servidor SQL descartável exclusivo para testes.");
        if (Environment.GetEnvironmentVariable("COMMERCE_TEST_DISPOSABLE_SERVER") != "1")
            throw new InvalidOperationException("O teste de migração exige um servidor SQL descartável exclusivo para testes.");
        if (Environment.GetEnvironmentVariable("COMMERCE_TEST_DISPOSABLE_SERVER") != "1")
            throw new InvalidOperationException("O teste de migração exige um servidor SQL descartável exclusivo para testes.");
        var original = Environment.GetEnvironmentVariable("COMMERCE_TEST_CONNECTION") ?? throw new InvalidOperationException("Defina COMMERCE_TEST_CONNECTION para um servidor SQL de testes local isolado.");
        var builder = new SqlConnectionStringBuilder(original);
        if (!builder.DataSource.StartsWith("127.0.0.1,", StringComparison.OrdinalIgnoreCase) && !builder.DataSource.StartsWith("localhost,", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("O teste de atualização exige SQL Server de testes no loopback local.");
        builder.InitialCatalog = $"CommerceManagerUpgradeTest_{Guid.NewGuid():N}";
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(builder.ConnectionString).Options);
        if (await db.Database.CanConnectAsync()) throw new InvalidOperationException("O banco de atualização já existe; nenhum dado será modificado.");
        var migrator = db.GetService<IMigrator>(); await migrator.MigrateAsync("20261129211428_ReversalSourceIntegrity");
        var company = Guid.NewGuid(); var partner = Guid.NewGuid(); var contribution = Guid.NewGuid(); var operation = Guid.NewGuid(); var cash = Guid.NewGuid(); var now = DateTimeOffset.UtcNow;
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO [Companies] ([Id],[Name],[CreatedAt]) VALUES ({company},{"Empresa teste"},{now})");
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO [BusinessPartner] ([Id],[CompanyId],[PersonType],[Name],[JoinedAt],[Active],[CreatedAt],[UpdatedAt]) VALUES ({partner},{company},{"Individual"},{"Sócio teste"},{new DateOnly(2025, 1, 1)},{true},{now},{now})");
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO [CapitalContribution] ([Id],[CompanyId],[PartnerId],[OperationId],[Amount],[EffectiveDate],[Description],[CreatedBy],[CreatedAt]) VALUES ({contribution},{company},{partner},{operation},{2000m},{new DateOnly(2025, 1, 1)},{"Aporte anterior"},{"test-user"},{now})");
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO [ContributionCashEntry] ([Id],[CompanyId],[ContributionId],[Amount],[EffectiveDate],[CreatedBy],[CreatedAt]) VALUES ({cash},{company},{contribution},{2000m},{new DateOnly(2025, 1, 1)},{"test-user"},{now})");
        await migrator.MigrateAsync();
        Assert.Equal(2000m, await db.Set<CapitalContribution>().Where(x => x.CompanyId == company && x.Id == contribution).Select(x => x.Amount).SingleAsync());
        Assert.Equal(2000m, await db.Set<ContributionCashEntry>().Where(x => x.CompanyId == company && x.Id == cash && x.ContributionId == contribution).Select(x => x.Amount).SingleAsync());
    }
}
