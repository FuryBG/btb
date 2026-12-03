using System.Globalization;

namespace Betty.ConsoleApp.Commands;

internal static class MoneyText
{
    public static string Format(decimal amount)
    {
        return "$" + amount.ToString("0.00", CultureInfo.InvariantCulture);
    }

    // Only digits and a decimal point are accepted, so "-5" and "1,50" are not amounts.
    public static bool TryParse(string text, out decimal amount)
    {
        return decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out amount);
    }
}
