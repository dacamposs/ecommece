namespace CommerceManager.Api.Finance;

/// <summary>Pure calculations for financial projections. Persistence and authorization are separate concerns.</summary>
public static class FinancialCalculations
{
    public static bool IsValidAmount(decimal amount) => amount > 0m && amount <= 9999999999999999.99m && decimal.Round(amount, 2) == amount;

    public static IReadOnlyList<Participation> ParticipationAt(IEnumerable<ContributionEvent> events, DateOnly asOf)
    {
        var capital = events.Where(x => x.EffectiveDate <= asOf)
            .GroupBy(x => x.PartnerId)
            .Select(g => new { PartnerId = g.Key, Amount = g.Sum(x => x.Amount) })
            .ToList();
        if (capital.Any(x => x.Amount < 0)) throw new InvalidOperationException("Capital integralizado não pode ser negativo.");
        var total = capital.Sum(x => x.Amount);
        return capital.Select(x => new Participation(x.PartnerId, x.Amount, total == 0 ? null : x.Amount / total * 100m)).ToList();
    }

    public static ReimbursementBalance Reimbursement(decimal originalAmount, IEnumerable<decimal> validSettlements)
    {
        if (!IsValidAmount(originalAmount)) throw new ArgumentOutOfRangeException(nameof(originalAmount));
        var settlements = validSettlements.ToList();
        if (settlements.Any(x => !IsValidAmount(x))) throw new ArgumentOutOfRangeException(nameof(validSettlements));
        var paid = settlements.Sum();
        if (paid > originalAmount) throw new InvalidOperationException("O total reembolsado excede a obrigação.");
        var pending = originalAmount - paid;
        return new ReimbursementBalance(paid, pending, pending == 0 ? "Settled" : paid == 0 ? "Pending" : "PartiallySettled");
    }
}

// Negative events represent explicit, dated reversals; they are never physical deletion.
public sealed record ContributionEvent(Guid PartnerId, decimal Amount, DateOnly EffectiveDate);
public sealed record Participation(Guid PartnerId, decimal Capital, decimal? Percentage);
public sealed record ReimbursementBalance(decimal Paid, decimal Pending, string Status);
