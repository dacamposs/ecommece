namespace CommerceManager.Api.Purchasing;

public sealed record AcquisitionLine(Guid Id, decimal Quantity, decimal UnitPrice, decimal Discount);
public sealed record AllocatedAcquisition(Guid Id, decimal Merchandise, decimal AllocatedCost, decimal TotalCost);

/// <summary>Allocates acquisition costs in cents using largest remainder, weighted by each net line value.</summary>
public static class AcquisitionCostAllocation
{
    public static IReadOnlyList<AllocatedAcquisition> Calculate(IEnumerable<AcquisitionLine> source, decimal additionalCosts)
    {
        if (additionalCosts < 0 || decimal.Round(additionalCosts, 2) != additionalCosts || additionalCosts > 999999999999.99m) throw new ArgumentOutOfRangeException(nameof(additionalCosts));
        var lines = source.ToList();
        if (lines.Count == 0 || lines.Select(x => x.Id).Distinct().Count() != lines.Count || lines.Any(x => x.Id == Guid.Empty || x.Quantity <= 0 || decimal.Round(x.Quantity, 4) != x.Quantity || x.UnitPrice < 0 || decimal.Round(x.UnitPrice, 2) != x.UnitPrice || x.Discount < 0 || decimal.Round(x.Discount, 2) != x.Discount)) throw new ArgumentException("Itens inválidos.", nameof(source));
        var baseValues = lines.Select(x => decimal.Round(checked(x.Quantity * x.UnitPrice), 2, MidpointRounding.AwayFromZero) - x.Discount).ToArray();
        if (baseValues.Any(x => x < 0)) throw new ArgumentException("Desconto superior ao valor do item.", nameof(source));
        var total = baseValues.Sum();
        if (total == 0 && additionalCosts > 0) throw new ArgumentException("Não é possível ratear custos sem valor de referência.", nameof(source));
        var cents = checked((long)(additionalCosts * 100m));
        var allocations = new long[lines.Count];
        if (cents > 0)
        {
            var shares = baseValues.Select((value, index) => { var exact = checked(cents * (value / total)); var floor = decimal.Floor(exact); return new { index, whole = (long)floor, remainder = exact - floor }; }).ToArray();
            foreach (var share in shares) allocations[share.index] = share.whole;
            var remaining = cents - allocations.Sum();
            foreach (var share in shares.OrderByDescending(x => x.remainder).ThenBy(x => lines[x.index].Id).Take(checked((int)remaining))) allocations[share.index]++;
        }
        return lines.Select((line, i) => new AllocatedAcquisition(line.Id, baseValues[i], allocations[i] / 100m, baseValues[i] + allocations[i] / 100m)).ToArray();
    }
}
