using FluentValidation;
using Football.Relational.Api.Http;
using Football.Relational.Domain;
using Football.Relational.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Football.Relational.Api.Endpoints;

// ---------- DTO ----------

public sealed record TimeInput(int? Minute, int? Added);
public sealed record TimeDto(int Minute, int Added);

public sealed record MatchInput(
    string? LeagueId, string? RoundId, string? StadiumId, string? HostTeamId, string? GuestTeamId,
    List<string?>? RefereeIds, DateTimeOffset? GameDate, string? Status);

public sealed record MatchResultDto(int HostScore, int GuestScore);

public sealed record MatchDto(
    string Id, string LeagueId, string RoundId, string StadiumId, string HostTeamId, string GuestTeamId,
    IReadOnlyList<string> RefereeIds, DateTime GameDate, string Status, MatchResultDto Result);

public sealed record LineupItemInput(string? TeamId, string? PlayerId, bool? Starting);
public sealed record LineupInput(List<LineupItemInput?>? Items);
public sealed record LineupItemDto(string TeamId, string PlayerId, bool Starting);

public sealed record PeriodEndItemInput(int? Period, TimeInput? Time);
public sealed record PeriodEndsInput(List<PeriodEndItemInput?>? Items);
public sealed record PeriodEndDto(int Period, TimeDto Time);

public sealed record SubstitutionInput(
    string? TeamId, string? PlayerOutId, string? PlayerInId, int? Period, TimeInput? Time, int? Sequence);
public sealed record SubstitutionDto(
    string Id, string MatchId, string TeamId, string PlayerOutId, string PlayerInId, int Period, TimeDto Time, int Sequence);

public sealed record EventInput(
    string? Type, string? TeamId, string? PlayerId, string? AssistPlayerId, int? Period, TimeInput? Time,
    int? Sequence, string? Description) : INormalizable<EventInput>
{
    public EventInput Normalize() => this with { Description = Description?.Trim() };
}
public sealed record EventDto(
    string Id, string MatchId, string Type, string TeamId, string PlayerId, string? AssistPlayerId,
    int Period, TimeDto Time, int Sequence, string Description);

// ---------- walidacja kształtu danych ----------

public sealed class MatchValidator : AbstractValidator<MatchInput>
{
    public MatchValidator()
    {
        RuleFor(x => x.LeagueId).Id();
        RuleFor(x => x.RoundId).Id();
        RuleFor(x => x.StadiumId).Id();
        RuleFor(x => x.HostTeamId).Id();
        RuleFor(x => x.GuestTeamId).Id()
            .NotEqual(x => x.HostTeamId).When(x => x.HostTeamId is not null)
            .WithMessage("Gospodarz i gość muszą być różnymi drużynami.");
        RuleFor(x => x.RefereeIds).NotNull().WithMessage(Rules.Required)
            .Must(ids => ids is null || ids.Distinct().Count() == ids.Count).WithMessage("Sędzia nie może się powtarzać.");
        RuleForEach(x => x.RefereeIds).Id();
        RuleFor(x => x.GameDate).Present();
        RuleFor(x => x.Status).Code(MatchStatuses.All);
    }
}

internal static class TimeRules
{
    /// <summary>Połowa i czas zdarzenia zgodnie z zasadami kontraktu (sekcja 5).</summary>
    public static void MatchTime<T>(this AbstractValidator<T> validator, Func<T, int?> period, Func<T, TimeInput?> time)
    {
        validator.RuleFor(x => x).Custom((x, ctx) =>
        {
            var p = period(x);
            var t = time(x);
            if (p is null) ctx.AddFailure("period", Rules.Required);
            if (t is null) { ctx.AddFailure("time", Rules.Required); return; }
            if (t.Minute is null) ctx.AddFailure("time.minute", Rules.Required);
            if (t.Added is null) ctx.AddFailure("time.added", Rules.Required);
            if (p is null || t.Minute is null || t.Added is null) return;
            if (Domain.MatchTime.Validate(p.Value, t.Minute.Value, t.Added.Value) is { } error) ctx.AddFailure("time", error);
        });
    }
}

public sealed class LineupValidator : AbstractValidator<LineupInput>
{
    public LineupValidator()
    {
        RuleFor(x => x.Items).NotNull().WithMessage(Rules.Required)
            .Must(items => items is null || items.Where(i => i?.PlayerId is not null).GroupBy(i => i!.PlayerId).All(g => g.Count() == 1))
            .WithMessage("Zawodnik może wystąpić w składzie tylko raz.");
        RuleForEach(x => x.Items).NotNull().WithMessage(Rules.Required).ChildRules(item =>
        {
            item.RuleFor(i => i!.TeamId).Id();
            item.RuleFor(i => i!.PlayerId).Id();
            item.RuleFor(i => i!.Starting).NotNull().WithMessage(Rules.Required);
        });
    }
}

public sealed class PeriodEndsValidator : AbstractValidator<PeriodEndsInput>
{
    public PeriodEndsValidator()
    {
        RuleFor(x => x.Items).NotNull().WithMessage(Rules.Required)
            .Must(items => items is null || items.Where(i => i?.Period is not null).GroupBy(i => i!.Period).All(g => g.Count() == 1))
            .WithMessage("Każda połowa może mieć tylko jeden koniec.");
        RuleForEach(x => x.Items).NotNull().WithMessage(Rules.Required).ChildRules(item =>
        {
            item.RuleFor(i => i).Custom((i, ctx) =>
            {
                if (i is null) return;
                if (i.Period is null) ctx.AddFailure("period", Rules.Required);
                if (i.Time?.Minute is null || i.Time.Added is null) { ctx.AddFailure("time", Rules.Required); return; }
                if (i.Period is { } p && MatchTime.ValidatePeriodEnd(p, i.Time.Minute.Value, i.Time.Added.Value) is { } error)
                    ctx.AddFailure("time", error);
            });
        });
    }
}

public sealed class SubstitutionValidator : AbstractValidator<SubstitutionInput>
{
    public SubstitutionValidator()
    {
        RuleFor(x => x.TeamId).Id();
        RuleFor(x => x.PlayerOutId).Id();
        RuleFor(x => x.PlayerInId).Id()
            .NotEqual(x => x.PlayerOutId).When(x => x.PlayerOutId is not null)
            .WithMessage("Zawodnik wchodzący musi być inny niż schodzący.");
        this.MatchTime(x => x.Period, x => x.Time);
        RuleFor(x => x.Sequence).Present().GreaterThan(0).WithMessage("Kolejność musi być dodatnią liczbą całkowitą.");
    }
}

public sealed class EventValidator : AbstractValidator<EventInput>
{
    public EventValidator()
    {
        RuleFor(x => x.Type).Code(EventTypes.All);
        RuleFor(x => x.TeamId).Id();
        RuleFor(x => x.PlayerId).Id();
        RuleFor(x => x.AssistPlayerId).OptionalId()
            .NotEqual(x => x.PlayerId).When(x => x.AssistPlayerId is not null)
            .WithMessage("Asystujący musi być innym zawodnikiem niż strzelec.")
            .Null().When(x => x.Type is not null && !EventTypes.AllowsAssist(x.Type))
            .WithMessage("Asysta dotyczy tylko bramki z gry lub z rzutu karnego.");
        this.MatchTime(x => x.Period, x => x.Time);
        RuleFor(x => x.Sequence).Present().GreaterThan(0).WithMessage("Kolejność musi być dodatnią liczbą całkowitą.");
        RuleFor(x => x.Description).NotNull().WithMessage(Rules.Required)
            .MaximumLength(FootballDbContext.DescriptionLength).WithMessage($"Opis może mieć najwyżej {FootballDbContext.DescriptionLength} znaków.");
    }
}

// ---------- endpointy ----------

public static class MatchEndpoints
{
    private const string MatchMissing = "Nie znaleziono meczu w wybranej bazie.";
    private const string DetailsConflict =
        "Mecz ma zapisany skład, zmiany lub zdarzenia drużyny, której dotyczy zmiana. Najpierw je usuń.";

    public static void MapMatches(this IEndpointRouteBuilder api)
    {
        api.MapResource("/matches", "Mecze", new Resource<Match, MatchInput, MatchDto>
        {
            NotFoundMessage = MatchMissing,
            Project = db => m => new MatchDto(
                m.Id.ToString(), m.LeagueId.ToString(), m.RoundId.ToString(), m.StadiumId.ToString(),
                m.HostTeamId.ToString(), m.GuestTeamId.ToString(),
                m.Referees.OrderBy(r => r.RefereeId).Select(r => r.RefereeId.ToString()).ToList(),
                m.GameDate, m.StatusCode,
                new MatchResultDto(
                    db.MatchScores.Where(s => s.MatchId == m.Id).Select(s => s.HostScore).FirstOrDefault(),
                    db.MatchScores.Where(s => s.MatchId == m.Id).Select(s => s.GuestScore).FirstOrDefault())),
            List = new ListSpec<Match>()
                .SortBy("gameDate", m => m.GameDate)
                .Filter("leagueId", ListFilter<Match>.ById((q, id, _) => q.Where(m => m.LeagueId == id)))
                .Filter("roundId", ListFilter<Match>.ById((q, id, _) => q.Where(m => m.RoundId == id)))
                .Filter("teamId", ListFilter<Match>.ById((q, id, _) => q.Where(m => m.HostTeamId == id || m.GuestTeamId == id)))
                .Filter("status", ListFilter<Match>.OneOf(MatchStatuses.All.Keys, (q, status) => q.Where(m => m.StatusCode == status))),
            LoadForUpdate = q => q.Include(m => m.Referees),
            Apply = ApplyMatchAsync,
        });

        var match = api.MapGroup("/matches/{matchId}").WithTags("Mecze");
        match.MapGet("/lineup", GetLineupAsync);
        match.MapPut("/lineup", PutLineupAsync).AddEndpointFilter<ValidationFilter<LineupInput>>();
        match.MapGet("/period-ends", GetPeriodEndsAsync);
        match.MapPut("/period-ends", PutPeriodEndsAsync).AddEndpointFilter<ValidationFilter<PeriodEndsInput>>();

        api.MapNestedResource("/matches/{parentId}/substitutions", "Mecze", new Resource<Substitution, SubstitutionInput, SubstitutionDto>
        {
            NotFoundMessage = "Nie znaleziono zmiany w tym meczu.",
            ParentNotFoundMessage = MatchMissing,
            ParentKey = s => s.MatchId,
            ParentExists = (db, id, ct) => db.Matches.AnyAsync(m => m.Id == id, ct),
            SetParent = (s, id) => s.MatchId = id,
            NestedOrder = q => q.OrderBy(s => s.Sequence),
            Project = _ => s => new SubstitutionDto(s.Id.ToString(), s.MatchId.ToString(), s.TeamId.ToString(),
                s.PlayerOutId.ToString(), s.PlayerInId.ToString(), s.Period, new TimeDto(s.Minute, s.Added), s.Sequence),
            Apply = ApplySubstitutionAsync,
        });

        api.MapNestedResource("/matches/{parentId}/events", "Mecze", new Resource<MatchEvent, EventInput, EventDto>
        {
            NotFoundMessage = "Nie znaleziono zdarzenia w tym meczu.",
            ParentNotFoundMessage = MatchMissing,
            ParentKey = e => e.MatchId,
            ParentExists = (db, id, ct) => db.Matches.AnyAsync(m => m.Id == id, ct),
            SetParent = (e, id) => e.MatchId = id,
            NestedOrder = q => q.OrderBy(e => e.Sequence),
            Project = _ => e => new EventDto(e.Id.ToString(), e.MatchId.ToString(), e.TypeCode, e.TeamId.ToString(),
                e.PlayerId.ToString(), e.AssistPlayerId == null ? null : e.AssistPlayerId.ToString(),
                e.Period, new TimeDto(e.Minute, e.Added), e.Sequence, e.Description),
            Apply = ApplyEventAsync,
        });
    }

    // ---------- mecz ----------

    private static async Task ApplyMatchAsync(ApplyContext<MatchInput, Match> ctx)
    {
        var (db, input, checks, ct) = (ctx.Db, ctx.Input, ctx.Checks, ctx.Ct);
        var league = await checks.RequireAsync<League>(input.LeagueId!, "leagueId", "Wskazana edycja ligi nie istnieje.");
        var stadium = await checks.RequireAsync<Stadium>(input.StadiumId!, "stadiumId", "Wskazany stadion nie istnieje.");
        var round = Ids.Parse(input.RoundId!);
        var host = Ids.Parse(input.HostTeamId!);
        var guest = Ids.Parse(input.GuestTeamId!);

        if (!checks.Has("leagueId"))
        {
            if (!await db.Rounds.AnyAsync(r => r.Id == round && r.LeagueId == league, ct))
                checks.Add("roundId", "Kolejka nie istnieje w tej edycji ligi.");
            if (!await db.LeagueTeams.AnyAsync(lt => lt.LeagueId == league && lt.TeamId == host, ct))
                checks.Add("hostTeamId", "Gospodarz nie uczestniczy w tej edycji ligi.");
            if (!await db.LeagueTeams.AnyAsync(lt => lt.LeagueId == league && lt.TeamId == guest, ct))
                checks.Add("guestTeamId", "Gość nie uczestniczy w tej edycji ligi.");
        }

        var referees = input.RefereeIds!.Select(id => Ids.Parse(id!)).ToHashSet();
        var known = await db.Referees.Where(r => referees.Contains(r.Id)).Select(r => r.Id).ToListAsync(ct);
        if (known.Count != referees.Count) checks.Add("refereeIds", "Co najmniej jeden ze wskazanych sędziów nie istnieje.");
        checks.ThrowIfAny();

        var match = ctx.Entity;
        if (!ctx.IsNew && (match.HostTeamId != host || match.GuestTeamId != guest))
        {
            // Szczegóły meczu odwołują się do drużyn: nie mogą zostać przypisane do drużyny spoza meczu.
            long[] teams = [host, guest];
            var orphaned = await db.Lineups.AnyAsync(l => l.MatchId == match.Id && !teams.Contains(l.TeamId), ct)
                || await db.Substitutions.AnyAsync(s => s.MatchId == match.Id && !teams.Contains(s.TeamId), ct)
                || await db.Events.AnyAsync(e => e.MatchId == match.Id && !teams.Contains(e.TeamId), ct);
            if (orphaned) throw ApiException.Conflict(ErrorCodes.MatchHasDetails, DetailsConflict);
        }

        match.LeagueId = league;
        match.RoundId = round;
        match.StadiumId = stadium;
        match.HostTeamId = host;
        match.GuestTeamId = guest;
        match.GameDate = input.GameDate!.Value.UtcDateTime;
        match.StatusCode = input.Status!;

        // Różnica zamiast podmiany całej kolekcji: ten sam klucz nie może być śledzony dwa razy.
        match.Referees.RemoveAll(r => !referees.Contains(r.RefereeId));
        foreach (var id in referees.Where(id => match.Referees.All(r => r.RefereeId != id)))
            match.Referees.Add(new MatchReferee { RefereeId = id });
    }

    // ---------- skład ----------

    private static async Task<ItemsResponse<LineupItemDto>> GetLineupAsync(string matchId, FootballDbContext db, CancellationToken ct)
    {
        var match = await LoadMatchAsync(matchId, db, ct);
        return new ItemsResponse<LineupItemDto>(await ReadLineupAsync(match.Id, db, ct));
    }

    private static async Task<ItemsResponse<LineupItemDto>> PutLineupAsync(
        string matchId, LineupInput input, FootballDbContext db, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var match = await LoadMatchAsync(matchId, db, ct, forUpdate: true);
        var checks = new Checks(db, ct);
        var matchDay = DateOnly.FromDateTime(match.GameDate);
        var entries = new List<LineupEntry>();

        for (var i = 0; i < input.Items!.Count; i++)
        {
            var item = input.Items[i]!;
            var team = Ids.Parse(item.TeamId!);
            var player = Ids.Parse(item.PlayerId!);
            if (team != match.HostTeamId && team != match.GuestTeamId)
                checks.Add($"items[{i}].teamId", "Drużyna nie gra w tym meczu.");
            else if (!await HasContractAsync(db, player, team, matchDay, ct))
                checks.Add($"items[{i}].playerId", "Zawodnik nie ma kontraktu z tą drużyną w dniu meczu.");
            entries.Add(new LineupEntry { MatchId = match.Id, TeamId = team, PlayerId = player, IsStarting = item.Starting!.Value });
        }
        checks.ThrowIfAny();

        // Zapisane zmiany muszą nadal pasować do składu.
        var substitutions = await db.Substitutions.Where(s => s.MatchId == match.Id).ToListAsync(ct);
        var broken = substitutions.Any(s =>
            !entries.Any(e => e.PlayerId == s.PlayerOutId && e.TeamId == s.TeamId)
            || !entries.Any(e => e.PlayerId == s.PlayerInId && e.TeamId == s.TeamId && !e.IsStarting));
        if (broken)
            throw ApiException.Conflict(ErrorCodes.MatchHasDetails,
                "Nowy skład nie obejmuje zawodników zapisanych w zmianach. Najpierw popraw lub usuń zmiany.");

        await db.Lineups.Where(l => l.MatchId == match.Id).ExecuteDeleteAsync(ct);
        db.Lineups.AddRange(entries);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new ItemsResponse<LineupItemDto>(await ReadLineupAsync(match.Id, db, ct));
    }

    private static Task<List<LineupItemDto>> ReadLineupAsync(long matchId, FootballDbContext db, CancellationToken ct) =>
        db.Lineups.AsNoTracking().Where(l => l.MatchId == matchId)
            .OrderBy(l => l.TeamId).ThenByDescending(l => l.IsStarting).ThenBy(l => l.PlayerId)
            .Select(l => new LineupItemDto(l.TeamId.ToString(), l.PlayerId.ToString(), l.IsStarting))
            .ToListAsync(ct);

    // ---------- końce połów ----------

    private static async Task<ItemsResponse<PeriodEndDto>> GetPeriodEndsAsync(string matchId, FootballDbContext db, CancellationToken ct)
    {
        var match = await LoadMatchAsync(matchId, db, ct);
        return new ItemsResponse<PeriodEndDto>(await ReadPeriodEndsAsync(match.Id, db, ct));
    }

    private static async Task<ItemsResponse<PeriodEndDto>> PutPeriodEndsAsync(
        string matchId, PeriodEndsInput input, FootballDbContext db, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var match = await LoadMatchAsync(matchId, db, ct, forUpdate: true);
        var ends = input.Items!.Select(i => new PeriodEnd
        {
            MatchId = match.Id, Period = i!.Period!.Value, Minute = i.Time!.Minute!.Value, Added = i.Time.Added!.Value,
        }).ToList();

        // Zapisane zdarzenia i zmiany nie mogą wypaść po nowym końcu połowy.
        var moments = await MomentsAsync(match.Id, db, ct);
        var checks = new Checks(db, ct);
        for (var i = 0; i < ends.Count; i++)
        {
            var end = new PeriodEndTime(ends[i].Period, ends[i].Minute, ends[i].Added);
            if (moments.Any(m => m.IsAfter(end)))
                checks.Add($"items[{i}].time", "W meczu są zdarzenia lub zmiany zapisane po tym końcu połowy.");
        }
        checks.ThrowIfAny();

        await db.PeriodEnds.Where(p => p.MatchId == match.Id).ExecuteDeleteAsync(ct);
        db.PeriodEnds.AddRange(ends);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new ItemsResponse<PeriodEndDto>(await ReadPeriodEndsAsync(match.Id, db, ct));
    }

    private static Task<List<PeriodEndDto>> ReadPeriodEndsAsync(long matchId, FootballDbContext db, CancellationToken ct) =>
        db.PeriodEnds.AsNoTracking().Where(p => p.MatchId == matchId).OrderBy(p => p.Period)
            .Select(p => new PeriodEndDto(p.Period, new TimeDto(p.Minute, p.Added)))
            .ToListAsync(ct);

    // ---------- zmiany ----------

    private static async Task ApplySubstitutionAsync(ApplyContext<SubstitutionInput, Substitution> ctx)
    {
        var (db, input, checks, ct) = (ctx.Db, ctx.Input, ctx.Checks, ctx.Ct);
        var match = await db.Matches.AsNoTracking().SingleAsync(m => m.Id == ctx.ParentId, ct);
        var self = ctx.Entity.Id;
        var team = Ids.Parse(input.TeamId!);
        var playerOut = Ids.Parse(input.PlayerOutId!);
        var playerIn = Ids.Parse(input.PlayerInId!);
        var time = new MatchTime(input.Period!.Value, input.Time!.Minute!.Value, input.Time.Added!.Value);

        if (team != match.HostTeamId && team != match.GuestTeamId)
        {
            checks.Add("teamId", "Drużyna nie gra w tym meczu.");
        }
        else
        {
            var lineup = await db.Lineups.AsNoTracking().Where(l => l.MatchId == match.Id && l.TeamId == team).ToListAsync(ct);
            if (lineup.All(l => l.PlayerId != playerOut))
                checks.Add("playerOutId", "Zawodnik schodzący nie jest w składzie tej drużyny.");
            if (lineup.FirstOrDefault(l => l.PlayerId == playerIn) is not { } entering)
                checks.Add("playerInId", "Zawodnik wchodzący nie jest w składzie tej drużyny.");
            else if (entering.IsStarting)
                checks.Add("playerInId", "Zawodnik wchodzący musi być rezerwowym.");

            var others = db.Substitutions.Where(s => s.MatchId == match.Id && s.Id != self);
            if (await others.AnyAsync(s => s.PlayerOutId == playerOut, ct))
                checks.Add("playerOutId", "Ten zawodnik już zszedł z boiska w innej zmianie.");
            if (await others.AnyAsync(s => s.PlayerInId == playerIn, ct))
                checks.Add("playerInId", "Ten zawodnik już wszedł na boisko w innej zmianie.");
        }

        await CheckTimeAgainstPeriodEndAsync(match.Id, time, checks, db, ct);
        checks.ThrowIfAny();
        await EnsureSequenceFreeAsync(match.Id, input.Sequence!.Value, eventId: 0, substitutionId: self, db, ct);

        var entity = ctx.Entity;
        entity.TeamId = team;
        entity.PlayerOutId = playerOut;
        entity.PlayerInId = playerIn;
        (entity.Period, entity.Minute, entity.Added) = (time.Period, time.Minute, time.Added);
        entity.Sequence = input.Sequence.Value;
    }

    // ---------- zdarzenia ----------

    private static async Task ApplyEventAsync(ApplyContext<EventInput, MatchEvent> ctx)
    {
        var (db, input, checks, ct) = (ctx.Db, ctx.Input, ctx.Checks, ctx.Ct);
        var match = await db.Matches.AsNoTracking().SingleAsync(m => m.Id == ctx.ParentId, ct);
        var team = Ids.Parse(input.TeamId!);
        var player = Ids.Parse(input.PlayerId!);
        var assist = Ids.ParseOptional(input.AssistPlayerId);
        var time = new MatchTime(input.Period!.Value, input.Time!.Minute!.Value, input.Time.Added!.Value);
        var matchDay = DateOnly.FromDateTime(match.GameDate);

        // Dla bramki samobójczej teamId to drużyna zawodnika, więc reguła przynależności jest ta sama.
        if (team != match.HostTeamId && team != match.GuestTeamId)
        {
            checks.Add("teamId", "Drużyna nie gra w tym meczu.");
        }
        else
        {
            if (!await HasContractAsync(db, player, team, matchDay, ct))
                checks.Add("playerId", "Zawodnik nie ma kontraktu z tą drużyną w dniu meczu.");
            if (assist is { } a && !await HasContractAsync(db, a, team, matchDay, ct))
                checks.Add("assistPlayerId", "Asystujący nie ma kontraktu z tą drużyną w dniu meczu.");
        }

        await CheckTimeAgainstPeriodEndAsync(match.Id, time, checks, db, ct);
        checks.ThrowIfAny();
        await EnsureSequenceFreeAsync(match.Id, input.Sequence!.Value, eventId: ctx.Entity.Id, substitutionId: 0, db, ct);

        var entity = ctx.Entity;
        entity.TypeCode = input.Type!;
        entity.TeamId = team;
        entity.PlayerId = player;
        entity.AssistPlayerId = assist;
        (entity.Period, entity.Minute, entity.Added) = (time.Period, time.Minute, time.Added);
        entity.Sequence = input.Sequence.Value;
        entity.Description = input.Description!;
    }

    // ---------- pomocnicze ----------

    private static async Task<Match> LoadMatchAsync(string matchId, FootballDbContext db, CancellationToken ct, bool forUpdate = false)
    {
        var id = Ids.FromRoute(matchId, MatchMissing);
        // FOR UPDATE blokuje mecz do końca transakcji, żeby równoległe zapisy szczegółów się nie przeplatały.
        var query = forUpdate
            ? db.Matches.FromSqlInterpolated($"SELECT * FROM matches WHERE id = {id} FOR UPDATE")
            : db.Matches.Where(m => m.Id == id);
        return await query.AsNoTracking().SingleOrDefaultAsync(ct) ?? throw ApiException.NotFound(MatchMissing);
    }

    /// <summary>Zawodnik należy do drużyny, gdy ma z nią kontrakt obowiązujący w danym dniu.</summary>
    private static Task<bool> HasContractAsync(FootballDbContext db, long player, long team, DateOnly day, CancellationToken ct) =>
        db.Contracts.AnyAsync(c => c.PlayerId == player && c.TeamId == team
            && c.StartDate <= day && (c.EndDate == null || c.EndDate >= day), ct);

    private static async Task CheckTimeAgainstPeriodEndAsync(long matchId, MatchTime time, Checks checks, FootballDbContext db, CancellationToken ct)
    {
        var end = await db.PeriodEnds.AsNoTracking()
            .Where(p => p.MatchId == matchId && p.Period == time.Period)
            .Select(p => new PeriodEndTime(p.Period, p.Minute, p.Added))
            .FirstOrDefaultAsync(ct);
        if (end != default && time.IsAfter(end))
            checks.Add("time", $"Ta chwila wypada po zapisanym końcu połowy ({end.Minute}+{end.Added}).");
    }

    /// <summary>Kolejność jest wspólna dla zdarzeń i zmian, bo obie serie wyznaczają przebieg meczu.</summary>
    private static async Task EnsureSequenceFreeAsync(long matchId, int sequence, long eventId, long substitutionId,
        FootballDbContext db, CancellationToken ct)
    {
        var taken = await db.Events.AnyAsync(e => e.MatchId == matchId && e.Sequence == sequence && e.Id != eventId, ct)
            || await db.Substitutions.AnyAsync(s => s.MatchId == matchId && s.Sequence == sequence && s.Id != substitutionId, ct);
        if (taken)
            throw ApiException.Conflict(ErrorCodes.Conflict, "Ta kolejność jest już zajęta przez inne zdarzenie lub zmianę w tym meczu.", "sequence");
    }

    private static async Task<List<MatchTime>> MomentsAsync(long matchId, FootballDbContext db, CancellationToken ct)
    {
        var events = await db.Events.AsNoTracking().Where(e => e.MatchId == matchId)
            .Select(e => new MatchTime(e.Period, e.Minute, e.Added)).ToListAsync(ct);
        var substitutions = await db.Substitutions.AsNoTracking().Where(s => s.MatchId == matchId)
            .Select(s => new MatchTime(s.Period, s.Minute, s.Added)).ToListAsync(ct);
        return [.. events, .. substitutions];
    }
}
