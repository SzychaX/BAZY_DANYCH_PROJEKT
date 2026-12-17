namespace Football.Relational.Domain;

/// <summary>Chwila meczu: połowa, minuta i czas doliczony (kontrakt v1, sekcja 5).</summary>
public readonly record struct MatchTime(int Period, int Minute, int Added)
{
    public const int FirstHalfEnd = 45;
    public const int SecondHalfEnd = 90;

    /// <summary>
    /// Połowa 1: minuty 0–45, połowa 2: 46–90. Czas doliczony jest nieujemny
    /// i dodatni wyłącznie przy 45. minucie pierwszej albo 90. minucie drugiej połowy.
    /// </summary>
    public static string? Validate(int period, int minute, int added)
    {
        if (period is not (1 or 2)) return "Połowa musi mieć wartość 1 albo 2.";
        if (added < 0) return "Czas doliczony nie może być ujemny.";
        var (min, max) = period == 1 ? (0, FirstHalfEnd) : (FirstHalfEnd + 1, SecondHalfEnd);
        if (minute < min || minute > max) return $"Minuta w tej połowie musi mieścić się w zakresie {min}–{max}.";
        if (added > 0 && minute != max) return $"Czas doliczony jest dozwolony tylko w {max}. minucie.";
        return null;
    }

    /// <summary>Koniec połowy zapisuje się jako 45+x albo 90+x.</summary>
    public static string? ValidatePeriodEnd(int period, int minute, int added)
    {
        if (period is not (1 or 2)) return "Połowa musi mieć wartość 1 albo 2.";
        if (added < 0) return "Czas doliczony nie może być ujemny.";
        var expected = period == 1 ? FirstHalfEnd : SecondHalfEnd;
        return minute == expected ? null : $"Koniec tej połowy zapisuje się w {expected}. minucie.";
    }

    /// <summary>Czy ta chwila wypada po zapisanym końcu połowy.</summary>
    public bool IsAfter(PeriodEndTime end) =>
        Period == end.Period && (Minute > end.Minute || (Minute == end.Minute && Added > end.Added));
}

public readonly record struct PeriodEndTime(int Period, int Minute, int Added);

/// <summary>
/// Ciągła oś czasu meczu bez przerwy między połowami. Druga połowa zaczyna się
/// po rzeczywistym końcu pierwszej, więc 46. minuta to jedna minuta od jej początku.
/// </summary>
public sealed class MatchClock
{
    private readonly int _firstHalfAdded;
    private readonly int _secondHalfAdded;

    /// <summary>Brak zapisanego końca połowy oznacza jej nominalny koniec bez doliczenia.</summary>
    public MatchClock(IEnumerable<PeriodEndTime> periodEnds)
    {
        foreach (var end in periodEnds)
        {
            if (end.Period == 1) _firstHalfAdded = end.Added;
            else if (end.Period == 2) _secondHalfAdded = end.Added;
        }
    }

    public int FirstHalfEnd => MatchTime.FirstHalfEnd + _firstHalfAdded;

    public int MatchEnd => ToAxis(new MatchTime(2, MatchTime.SecondHalfEnd, _secondHalfAdded));

    public int ToAxis(MatchTime time) => time.Period == 1
        ? time.Minute + time.Added
        : FirstHalfEnd + (time.Minute - MatchTime.FirstHalfEnd) + time.Added;
}
