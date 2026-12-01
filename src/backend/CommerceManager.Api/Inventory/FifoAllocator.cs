namespace CommerceManager.Api.Inventory;

public sealed record AvailableLot(Guid Id, DateOnly ReceivedAt, DateOnly? ExpiresAt, decimal Quantity, decimal UnitCost, DateTimeOffset? CreatedAt = null);
public sealed record LotConsumption(Guid LotId, decimal Quantity, decimal UnitCost, decimal TotalCost);

/// <summary>Pure FIFO allocation. The caller must lock and persist lots and movements atomically.</summary>
public static class FifoAllocator
{
    public static IReadOnlyList<LotConsumption> Allocate(IEnumerable<AvailableLot> lots, decimal quantity, DateOnly effectiveDate)
    {
        if (quantity <= 0 || decimal.Round(quantity, 4) != quantity) throw new ArgumentOutOfRangeException(nameof(quantity));
        var all = lots.ToList();
        if (all.Any(x => x.Id == Guid.Empty || x.Quantity < 0 || x.UnitCost < 0 || decimal.Round(x.Quantity, 4) != x.Quantity) || all.Select(x => x.Id).Distinct().Count() != all.Count) throw new ArgumentException("Lotes inválidos.", nameof(lots));
        var eligible = all.Where(x => x.Quantity > 0 && x.ReceivedAt <= effectiveDate && (!x.ExpiresAt.HasValue || x.ExpiresAt.Value >= effectiveDate)).OrderBy(x => x.ReceivedAt).ThenBy(x => x.CreatedAt ?? DateTimeOffset.MinValue).ThenBy(x => x.Id);
        var result = new List<LotConsumption>(); var remaining = quantity;
        foreach (var lot in eligible)
        {
            var consumed = Math.Min(lot.Quantity, remaining);
            result.Add(new LotConsumption(lot.Id, consumed, lot.UnitCost, checked(consumed * lot.UnitCost)));
            remaining -= consumed;
            if (remaining == 0) return result;
        }
        throw new InvalidOperationException("Estoque disponível insuficiente.");
    }
}
