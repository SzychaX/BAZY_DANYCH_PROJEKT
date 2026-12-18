namespace Football.Relational.Domain;

/// <summary>Dane jednego meczu potrzebne do policzenia minut zawodnika.</summary>
public sealed record PlayerMatchSheet(
    bool InLineup,
    bool IsStarting,
    MatchTime? SubstitutedIn,
    MatchTime? SubstitutedOut,
    MatchTime? SentOff,
    IReadOnlyCollection<PeriodEndTime> PeriodEnds);

public static class PlayerMinutes
{
    /// <summary>
    /// Zwraca liczbę minut występu albo null, gdy zawodnik nie zagrał.
    /// Gracz pierwszego składu wchodzi w czasie 0, rezerwowy w chwili zmiany.
    /// Schodzi przy zmianie, przy czerwonej kartce albo z końcem meczu, zależnie od tego, co nastąpi pierwsze.
    /// </summary>
    public static int? Calculate(PlayerMatchSheet sheet)
    {
        if (!sheet.InLineup) return null;
        var clock = new MatchClock(sheet.PeriodEnds);

        int start;
        if (sheet.IsStarting) start = 0;
        else if (sheet.SubstitutedIn is { } entered) start = clock.ToAxis(entered);
        else return null;

        var end = clock.MatchEnd;
        if (sheet.SubstitutedOut is { } leftAt) end = Math.Min(end, clock.ToAxis(leftAt));
        if (sheet.SentOff is { } sentOffAt) end = Math.Min(end, clock.ToAxis(sentOffAt));
        return Math.Max(0, end - start);
    }
}
