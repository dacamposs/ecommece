using CommerceManager.Api.Purchasing;
namespace CommerceManager.IntegrationTests;

public class AcquisitionCostAllocationTests
{
    [Fact] public void AllocatesFreightExactlyWithoutLosingCents() { var a = Guid.Parse("00000000-0000-0000-0000-000000000001"); var b = Guid.Parse("00000000-0000-0000-0000-000000000002"); var c = Guid.Parse("00000000-0000-0000-0000-000000000003"); var result = AcquisitionCostAllocation.Calculate([new(a, 1, 10, 0), new(b, 1, 10, 0), new(c, 1, 10, 0)], 1m); Assert.Equal(1m, result.Sum(x => x.AllocatedCost)); Assert.Equal(0.34m, result.Single(x => x.Id == a).AllocatedCost); Assert.Equal(31m, result.Sum(x => x.TotalCost)); }
    [Fact] public void UsesNetValueForAllocation() { var a = Guid.NewGuid(); var b = Guid.NewGuid(); var result = AcquisitionCostAllocation.Calculate([new(a, 1, 100, 50), new(b, 1, 100, 0)], 15m); Assert.Equal(5m, result.Single(x => x.Id == a).AllocatedCost); Assert.Equal(10m, result.Single(x => x.Id == b).AllocatedCost); }
    [Fact] public void RejectsInvalidDiscountAndNoAllocationBasis() { var a = Guid.NewGuid(); Assert.Throws<ArgumentException>(() => AcquisitionCostAllocation.Calculate([new(a, 1, 10, 11)], 0)); Assert.Throws<ArgumentException>(() => AcquisitionCostAllocation.Calculate([new(a, 1, 0, 0)], 1)); }
}
