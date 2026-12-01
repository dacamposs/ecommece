using CommerceManager.Api.Catalog;
namespace CommerceManager.IntegrationTests;

public class UnitConversionTests
{
    [Theory]
    [InlineData("1", "l", "ml", "1000")]
    [InlineData("1000", "g", "kg", "1")]
    [InlineData("3", "unit", "unit", "3")]
    public void ConvertsWithinDimension(string quantity, string source, string destination, string expected) => Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), UnitConversion.Convert(decimal.Parse(quantity, System.Globalization.CultureInfo.InvariantCulture), source, destination));
    [Fact] public void RejectsMassToVolume() => Assert.Throws<ArgumentException>(() => UnitConversion.Convert(1m, "kg", "l"));
}
