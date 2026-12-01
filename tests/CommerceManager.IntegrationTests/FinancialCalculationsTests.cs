using CommerceManager.Api.Finance;

namespace CommerceManager.IntegrationTests;

public class FinancialCalculationsTests
{
    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.001")]
    public void RejectsInvalidAmounts(string amount) => Assert.False(FinancialCalculations.IsValidAmount(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture)));

    [Fact]
    public void ParticipationUsesEffectiveDateAndActualCapital()
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid();
        var events = new[] { new ContributionEvent(a, 2000m, new(2025, 1, 1)), new ContributionEvent(b, 2000m, new(2025, 1, 1)), new ContributionEvent(a, 1000m, new(2025, 2, 1)) };
        var earlier = FinancialCalculations.ParticipationAt(events, new(2025, 1, 31));
        Assert.All(earlier, p => Assert.Equal(50m, p.Percentage));
        var later = FinancialCalculations.ParticipationAt(events, new(2025, 2, 1));
        Assert.Equal(60m, later.Single(p => p.PartnerId == a).Percentage);
        Assert.Equal(40m, later.Single(p => p.PartnerId == b).Percentage);
    }

    [Fact]
    public void SettlementsDetermineBalanceWithoutExceedingObligation()
    {
        Assert.Equal(new ReimbursementBalance(0m, 500m, "Pending"), FinancialCalculations.Reimbursement(500m, []));
        Assert.Equal(new ReimbursementBalance(200m, 300m, "PartiallySettled"), FinancialCalculations.Reimbursement(500m, [200m]));
        Assert.Equal(new ReimbursementBalance(500m, 0m, "Settled"), FinancialCalculations.Reimbursement(500m, [200m, 300m]));
        Assert.Throws<InvalidOperationException>(() => FinancialCalculations.Reimbursement(500m, [200m, 301m]));
    }

    [Fact]
    public void ReversalCannotProduceNegativeCapital() => Assert.Throws<InvalidOperationException>(() => FinancialCalculations.ParticipationAt([new ContributionEvent(Guid.NewGuid(), -1m, new(2025, 1, 1))], new(2025, 1, 1)));
}
