using System.Globalization;

/// <summary>Formats display prices without changing the invariant payment culture.</summary>
public static class Display
{
    public static string Money(decimal amount) => amount.ToString(amount % 1 == 0 ? "N0" : "N2", CultureInfo.GetCultureInfo("ru-RU")) + " руб.";
}
