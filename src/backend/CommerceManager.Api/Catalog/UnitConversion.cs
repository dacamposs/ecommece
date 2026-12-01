namespace CommerceManager.Api.Catalog;

public static class UnitConversion
{
    private static readonly Dictionary<string, (string Dimension, decimal Factor)> Units = new() { ["unit"] = ("count", 1m), ["ml"] = ("volume", 1m), ["l"] = ("volume", 1000m), ["g"] = ("mass", 1m), ["kg"] = ("mass", 1000m) };
    public static decimal Convert(decimal amount, string source, string destination)
    {
        if (amount < 0 || !Units.TryGetValue(source, out var from) || !Units.TryGetValue(destination, out var to) || from.Dimension != to.Dimension) throw new ArgumentException("Conversão de unidades inválida.");
        return checked(amount * from.Factor / to.Factor);
    }
}
