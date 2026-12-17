using FluentValidation;
using Football.Relational.Api.Http;
using Football.Relational.Domain;
using Football.Relational.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Football.Relational.Api.Endpoints;

public sealed record LeagueTeamInput(string? TeamId);

public sealed record RoundInput(int? Number);
public sealed record RoundDto(string Id, string LeagueId, int Number);

public sealed record StandingDto(
    int Position, string TeamId, string TeamName, int Played, int Won, int Drawn, int Lost,
    int GoalsFor, int GoalsAgainst, int GoalDifference, int Points);

public sealed record TopScorerDto(int Position, string PlayerId, string FirstName, string LastName, int Goals);

public sealed class LeagueTeamValidator : AbstractValidator<LeagueTeamInput>
{
    public LeagueTeamValidator() => RuleFor(x => x.TeamId).Id();
}

public sealed class RoundValidator : AbstractValidator<RoundInput>
{
    public RoundValidator() =>
        RuleFor(x => x.Number).Present().GreaterThan(0).WithMessage("Numer kolejki musi być dodatnią liczbą całkowitą.");
}

public static class LeagueEndpoints
{
    private const string LeagueMissing = "Nie znaleziono edycji ligi w wybranej bazie.";

    public static void MapLeagueDetails(this IEndpointRouteBuilder api)
    {
        var league = api.MapGroup("/leagues/{leagueId}").WithTags("Ligi");

        league.MapGet("/teams", async (string leagueId, FootballDbContext db, CancellationToken ct) =>
        {
            var id = await RequireLeagueAsync(leagueId, db, ct);
            var items = await db.Teams.AsNoTracking()
                .Where(t => db.LeagueTeams.Any(lt => lt.LeagueId == id && lt.TeamId == t.Id))
                .OrderBy(t => t.Name).ThenBy(t => t.Id)
                .Select(BaseResourceEndpoints.TeamProjection).ToListAsync(ct);
            return new ItemsResponse<TeamDto>(items);
        });

        league.MapPost("/teams", async (HttpContext http, string leagueId, LeagueTeamInput input, FootballDbContext db, CancellationToken ct) =>
        {
            var id = await RequireLeagueAsync(leagueId, db, ct);
            var checks = new Checks(db, ct);
            var teamId = await checks.RequireAsync<Team>(input.TeamId!, "teamId", "Wskazana drużyna nie istnieje.");
            checks.ThrowIfAny();
            if (await db.LeagueTeams.AnyAsync(lt => lt.LeagueId == id && lt.TeamId == teamId, ct))
                throw ApiException.Conflict(ErrorCodes.Conflict, "Drużyna już uczestniczy w tej edycji.", "teamId");

            db.LeagueTeams.Add(new LeagueTeam { LeagueId = id, TeamId = teamId });
            await db.SaveChangesAsync(ct);
            var team = await db.Teams.AsNoTracking().Where(t => t.Id == teamId)
                .Select(BaseResourceEndpoints.TeamProjection).SingleAsync(ct);
            return Results.Created($"{http.Request.PathBase}{http.Request.Path.Value!.TrimEnd('/')}/{Ids.Format(teamId)}", team);
        }).AddEndpointFilter<ValidationFilter<LeagueTeamInput>>();

        league.MapDelete("/teams/{teamId}", async (string leagueId, string teamId, FootballDbContext db, CancellationToken ct) =>
        {
            var id = await RequireLeagueAsync(leagueId, db, ct);
            const string notMember = "Drużyna nie uczestniczy w tej edycji.";
            var team = Ids.FromRoute(teamId, notMember);
            // Mecze edycji odwołują się do uczestnika złożonym kluczem obcym, więc baza zgłosi 409.
            var deleted = await db.LeagueTeams.Where(lt => lt.LeagueId == id && lt.TeamId == team).ExecuteDeleteAsync(ct);
            return deleted == 0 ? throw ApiException.NotFound(notMember) : Results.NoContent();
        });

        league.MapGet("/standings", async (string leagueId, FootballDbContext db, CancellationToken ct) =>
        {
            var id = await RequireLeagueAsync(leagueId, db, ct);
            var items = await db.Standings.AsNoTracking()
                .Where(s => s.LeagueId == id)
                .OrderBy(s => s.Position).ThenBy(s => s.TeamName).ThenBy(s => s.TeamId)
                .Select(s => new StandingDto(s.Position, s.TeamId.ToString(), s.TeamName, s.Played, s.Won, s.Drawn,
                    s.Lost, s.GoalsFor, s.GoalsAgainst, s.GoalDifference, s.Points))
                .ToListAsync(ct);
            return new ItemsResponse<StandingDto>(items);
        });

        league.MapGet("/top-scorers", async (string leagueId, FootballDbContext db, CancellationToken ct) =>
        {
            var id = await RequireLeagueAsync(leagueId, db, ct);
            var items = await db.TopScorers.AsNoTracking()
                .Where(s => s.LeagueId == id)
                .OrderBy(s => s.Position).ThenBy(s => s.LastName).ThenBy(s => s.FirstName).ThenBy(s => s.PlayerId)
                .Select(s => new TopScorerDto(s.Position, s.PlayerId.ToString(), s.FirstName, s.LastName, s.Goals))
                .ToListAsync(ct);
            return new ItemsResponse<TopScorerDto>(items);
        });

        api.MapNestedResource("/leagues/{parentId}/rounds", "Ligi", new Resource<Round, RoundInput, RoundDto>
        {
            NotFoundMessage = "Nie znaleziono kolejki w tej edycji ligi.",
            ParentNotFoundMessage = LeagueMissing,
            ParentKey = r => r.LeagueId,
            ParentExists = (db, id, ct) => db.Leagues.AnyAsync(l => l.Id == id, ct),
            SetParent = (r, id) => r.LeagueId = id,
            NestedOrder = q => q.OrderBy(r => r.Number),
            Project = _ => r => new RoundDto(r.Id.ToString(), r.LeagueId.ToString(), r.Number),
            Apply = async ctx =>
            {
                var number = ctx.Input.Number!.Value;
                if (await ctx.Db.Rounds.AnyAsync(r => r.LeagueId == ctx.ParentId && r.Number == number && r.Id != ctx.Entity.Id, ctx.Ct))
                    throw ApiException.Conflict(ErrorCodes.Conflict, "Kolejka o tym numerze już istnieje w tej edycji.", "number");
                ctx.Entity.Number = number;
            },
        });
    }

    private static async Task<long> RequireLeagueAsync(string leagueId, FootballDbContext db, CancellationToken ct)
    {
        var id = Ids.FromRoute(leagueId, LeagueMissing);
        return await db.Leagues.AnyAsync(l => l.Id == id, ct) ? id : throw ApiException.NotFound(LeagueMissing);
    }
}
