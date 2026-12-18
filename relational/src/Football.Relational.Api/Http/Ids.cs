using System.Globalization;

namespace Football.Relational.Api.Http;

/// <summary>
/// W bazie klucze są liczbami, w API nieprzezroczystymi łańcuchami.
/// Łańcuch, który nie jest poprawnym kluczem, wskazuje rekord, który nie istnieje.
/// </summary>
public static class Ids
{
    public static bool TryParse(string? text, out long id) =>
        long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out id) && id > 0;

    public static bool IsValid(string? text) => TryParse(text, out _);

    /// <summary>Do użycia po walidacji wejścia.</summary>
    public static long Parse(string text) =>
        TryParse(text, out var id) ? id : throw new ArgumentException("Nieprawidłowy identyfikator.", nameof(text));

    public static long? ParseOptional(string? text) => text is null ? null : Parse(text);

    /// <summary>Identyfikator z adresu: niepoprawny oznacza 404, a nie 400.</summary>
    public static long FromRoute(string text, string? notFoundMessage = null) =>
        TryParse(text, out var id) ? id : throw (notFoundMessage is null ? ApiException.NotFound() : ApiException.NotFound(notFoundMessage));

    public static string Format(long id) => id.ToString(CultureInfo.InvariantCulture);

    public static string? Format(long? id) => id?.ToString(CultureInfo.InvariantCulture);
}
