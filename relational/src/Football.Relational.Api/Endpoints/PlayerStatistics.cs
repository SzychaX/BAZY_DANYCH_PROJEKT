using Football.Relational.Api.Http;
using Football.Relational.Domain;
using Football.Relational.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Football.Relational.Api.Endpoints;

public sealed record PlayerStatisticsDto(
    string PlayerId, string? LeagueId, string? TeamId,
    int Appearances, int Minutes, int Goals, int Assists, int YellowCards, int RedCards);

/// <summary>
/// Statystyki z zakończonych meczów. Bramki, asysty i kartki pochodzą ze zdarzeń,
/// a występy i minuty ze składu, zmian, wykluczeń i końców połów (kontrakt, sekcja 5).
/// </summary>
public static class PlayerStatistics
{
    public static async Task<PlayerStatisticsDto> GetAsync(
        string playerId, HttpRequest request, FootballDbContext db, CancellationToken ct)
    {
        const string missing = "Nie znaleziono zawodnika w wybranej bazie.";
        var player = Ids.FromRoute(playerId, missing);
        var league = OptionalId(request, "leagueId");
        var team = OptionalId(request, "teamId");
        if (!await db.Players.AnyAsync(p => p.Id == player, ct)) throw ApiException.NotFound(missing);

        var finished = db.Matches.Where(m => m.StatusCode == MatchStatuses.Finished && (league == null || m.LeagueId == league));

        var events = await db.Events.AsNoTracking()
            .Where(e => (e.PlayerId == player || e.AssistPlayerId == player) && (team == null || e.TeamId == team)
                && finished.Any(m => m.Id == e.MatchId))
            .ToListAsync(ct);

        var lineups = await db.Lineups.AsNoTracking()
            .Where(l => l.PlayerId == player && (team == null || l.TeamId == team) && finished.Any(m => m.Id == l.MatchId))
            .ToListAsync(ct);
        var matchIds = lineups.Select(l => l.MatchId).ToList();
        var substitutions = await db.Substitutions.AsNoTracking()
            .Where(s => matchIds.Contains(s.MatchId) && (s.PlayerInId == player || s.PlayerOutId == player))
            .ToListAsync(ct);
        var periodEnds = (await db.PeriodEnds.AsNoTracking().Where(p => matchIds.Contains(p.MatchId)).ToListAsync(ct))
            .ToLookup(p => p.MatchId, p => new PeriodEndTime(p.Period, p.Minute, p.Added));

        var appearances = 0;
        var minutes = 0;
        foreach (var entry in lineups)
        {
            var sheet = new PlayerMatchSheet(
                InLineup: true,
                IsStarting: entry.IsStarting,
                SubstitutedIn: TimeOf(substitutions.FirstOrDefault(s => s.MatchId == entry.MatchId && s.PlayerInId == player)),
                SubstitutedOut: TimeOf(substitutions.FirstOrDefault(s => s.MatchId == entry.MatchId && s.PlayerOutId == player)),
                SentOff: events
                    .Where(e => e.MatchId == entry.MatchId && e.PlayerId == player && e.TypeCode == EventTypes.RedCard)
                    .OrderBy(e => e.Sequence)
                    .Select(e => (MatchTime?)new MatchTime(e.Period, e.Minute, e.Added))
                    .FirstOrDefault(),
                PeriodEnds: [.. periodEnds[entry.MatchId]]);
            if (PlayerMinutes.Calculate(sheet) is { } played)
            {
                appearances++;
                minutes += played;
            }
        }

        var own = events.Where(e => e.PlayerId == player).ToList();
        return new PlayerStatisticsDto(
            Ids.Format(player), Ids.Format(league), Ids.Format(team),
            appearances, minutes,
            Goals: own.Count(e => EventTypes.IsScoredForOwnTeam(e.TypeCode)),
            Assists: events.Count(e => e.AssistPlayerId == player),
            YellowCards: own.Count(e => e.TypeCode == EventTypes.YellowCard),
            RedCards: own.Count(e => e.TypeCode == EventTypes.RedCard));
    }

    private static MatchTime? TimeOf(Substitution? s) => s is null ? null : new MatchTime(s.Period, s.Minute, s.Added);

    private static long? OptionalId(HttpRequest request, string name)
    {
        if (!request.Query.TryGetValue(name, out var value)) return null;
        return Ids.TryParse(value, out var id) ? id : throw ApiException.Validation(name, "Nieprawidłowy identyfikator.");
    }
}
