using CommerceManager.Api.Pricing;
namespace CommerceManager.IntegrationTests;

public class PricingMathTests
{
    [Fact] public void CalculatesTargetPriceAndMargin() { Assert.Equal(16.67m, PricingMath.Suggest(10m, 40m, 0m, 0m)); Assert.Equal(50m, PricingMath.Margin(20m, 10m, 0m, 0m)); }
    [Fact] public void RejectsInvalidDenominatorAndUnknownCost() { Assert.Throws<ArgumentException>(() => PricingMath.Suggest(10m, 90m, 10m, 0m)); Assert.Null(PricingMath.Suggest(null, 10m, 0m, 0m)); Assert.Null(PricingMath.Margin(0m, 10m, 0m, 0m)); }
}
