using CommerceManager.Api.Inventory;
namespace CommerceManager.IntegrationTests;

public class FifoAllocatorTests
{
    [Fact] public void ConsumesOldestEligibleLotsAtHistoricCost() { var a = Guid.NewGuid(); var b = Guid.NewGuid(); var lots = new[] { new AvailableLot(b, new(2025, 2, 1), null, 10m, 12m), new AvailableLot(a, new(2025, 1, 1), null, 10m, 10m) }; var result = FifoAllocator.Allocate(lots, 12m, new(2025, 3, 1)); Assert.Equal(a, result[0].LotId); Assert.Equal(10m, result[0].Quantity); Assert.Equal(b, result[1].LotId); Assert.Equal(2m, result[1].Quantity); Assert.Equal(124m, result.Sum(x => x.TotalCost)); }
    [Fact] public void RejectsInsufficientOrExpiredStock() { var lots = new[] { new AvailableLot(Guid.NewGuid(), new(2025, 1, 1), new(2025, 1, 31), 10m, 1m) }; Assert.Throws<InvalidOperationException>(() => FifoAllocator.Allocate(lots, 1m, new(2025, 2, 1))); }
    [Fact] public void RejectsFutureReceiptsAndInvalidQuantity() { var lots = new[] { new AvailableLot(Guid.NewGuid(), new(2025, 2, 1), null, 10m, 1m) }; Assert.Throws<InvalidOperationException>(() => FifoAllocator.Allocate(lots, 1m, new(2025, 1, 1))); Assert.Throws<ArgumentOutOfRangeException>(() => FifoAllocator.Allocate(lots, 0m, new(2025, 2, 1))); }
    [Fact] public void UsesDeterministicOrderWhenDatesMatch() { var a = Guid.Parse("00000000-0000-0000-0000-000000000001"); var b = Guid.Parse("00000000-0000-0000-0000-000000000002"); var result = FifoAllocator.Allocate([new(b, new(2025, 1, 1), null, 1m, 2m), new(a, new(2025, 1, 1), null, 1m, 1m)], 1m, new(2025, 1, 1)); Assert.Equal(a, result.Single().LotId); }
}
