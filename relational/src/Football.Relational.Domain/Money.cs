using System.Globalization;
using System.Text.RegularExpressions;

namespace Football.Relational.Domain;

/// <summary>Kwoty w API są łańcuchami: do 10 cyfr przed kropką i dokładnie 2 po niej.</summary>
public static partial class Money
{
    [GeneratedRegex(@"^\d{1,10}\.\d{2}$")]
    private static partial Regex Pattern();

    public static bool TryParse(string? text, out decimal value)
    {
        value = 0;
        return text is not null && Pattern().IsMatch(text)
            && decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);
    }

    public static string? Format(decimal? value) =>
        value?.ToString("0.00", CultureInfo.InvariantCulture);
}
