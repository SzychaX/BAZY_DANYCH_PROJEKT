using FluentValidation;
using Football.Relational.Api.Http;
using Football.Relational.Domain;
using Football.Relational.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Football.Relational.Api.Endpoints;

// ---------- DTO ----------

public sealed record CountryInput(string? Name, string? IsoCode) : INormalizable<CountryInput>
{
    public CountryInput Normalize() => this with { Name = Name?.Trim(), IsoCode = IsoCode?.Trim().ToUpperInvariant() };
}
public sealed record CountryDto(string Id, string Name, string IsoCode);

public sealed record CompetitionInput(string? Name, string? CountryId, int? Tier) : INormalizable<CompetitionInput>
{
    public CompetitionInput Normalize() => this with { Name = Name?.Trim() };
}
public sealed record CompetitionDto(string Id, string Name, string CountryId, int Tier);

public sealed record SeasonInput(string? Name, DateOnly? StartDate, DateOnly? EndDate) : INormalizable<SeasonInput>
{
    public SeasonInput Normalize() => this with { Name = Name?.Trim() };
}
public sealed record SeasonDto(string Id, string Name, DateOnly StartDate, DateOnly EndDate);

public sealed record LeagueInput(string? CompetitionId, string? SeasonId, string? Name) : INormalizable<LeagueInput>
{
    public LeagueInput Normalize() => this with { Name = Name?.Trim() };
}
public sealed record LeagueDto(string Id, string CompetitionId, string SeasonId, string Name);

public sealed record StadiumInput(string? Name, string? City, int? Capacity, string? CountryId) : INormalizable<StadiumInput>
{
    public StadiumInput Normalize() => this with { Name = Name?.Trim(), City = City?.Trim() };
}
public sealed record StadiumDto(string Id, string Name, string City, int? Capacity, string CountryId);

public sealed record TeamInput(string? Name, string? City, int? FoundedYear, string? CountryId, string? HomeStadiumId)
    : INormalizable<TeamInput>
{
    public TeamInput Normalize() => this with { Name = Name?.Trim(), City = City?.Trim() };
}
public sealed record TeamDto(string Id, string Name, string City, int FoundedYear, string CountryId, string? HomeStadiumId);

public sealed record PersonInput(string? FirstName, string? LastName, DateOnly? BirthDate, string? CountryId)
    : INormalizable<PersonInput>
{
    public PersonInput Normalize() => this with { FirstName = FirstName?.Trim(), LastName = LastName?.Trim() };
}
public sealed record PersonDto(string Id, string FirstName, string LastName, DateOnly BirthDate, string CountryId);

public sealed record RefereeInput(string? FirstName, string? LastName, string? CountryId) : INormalizable<RefereeInput>
{
    public RefereeInput Normalize() => this with { FirstName = FirstName?.Trim(), LastName = LastName?.Trim() };
}
public sealed record RefereeDto(string Id, string FirstName, string LastName, string CountryId);

// ---------- walidacja kształtu danych ----------

public sealed class CountryValidator : AbstractValidator<CountryInput>
{
    public CountryValidator()
    {
        RuleFor(x => x.Name).Name(150);
        RuleFor(x => x.IsoCode).NotNull().WithMessage(Rules.Required)
            .Matches("^[A-Z]{2}$").WithMessage("Kod musi mieć dwie litery zgodnie z ISO 3166-1 alpha-2, np. PL.");
    }
}

public sealed class CompetitionValidator : AbstractValidator<CompetitionInput>
{
    public CompetitionValidator()
    {
        RuleFor(x => x.Name).Name(150);
        RuleFor(x => x.CountryId).Id();
        RuleFor(x => x.Tier).Present().GreaterThan(0).WithMessage("Poziom rozgrywek musi być dodatnią liczbą całkowitą.");
    }
}

public sealed class SeasonValidator : AbstractValidator<SeasonInput>
{
    public SeasonValidator()
    {
        RuleFor(x => x.Name).Name(50);
        RuleFor(x => x.StartDate).Present();
        RuleFor(x => x.EndDate).Present();
        this.Period(x => x.StartDate, x => x.EndDate);
    }
}

public sealed class LeagueValidator : AbstractValidator<LeagueInput>
{
    public LeagueValidator()
    {
        RuleFor(x => x.CompetitionId).Id();
        RuleFor(x => x.SeasonId).Id();
        RuleFor(x => x.Name).Name(150);
    }
}

public sealed class StadiumValidator : AbstractValidator<StadiumInput>
{
    public StadiumValidator()
    {
        RuleFor(x => x.Name).Name(150);
        RuleFor(x => x.City).Name(100, "Miasto");
        RuleFor(x => x.Capacity).GreaterThan(0).When(x => x.Capacity is not null)
            .WithMessage("Pojemność musi być dodatnią liczbą całkowitą.");
        RuleFor(x => x.CountryId).Id();
    }
}

public sealed class TeamValidator : AbstractValidator<TeamInput>
{
    public TeamValidator()
    {
        RuleFor(x => x.Name).Name(150);
        RuleFor(x => x.City).Name(100, "Miasto");
        RuleFor(x => x.FoundedYear).Present()
            .Must(y => y is null || (y >= 1800 && y <= DateTime.UtcNow.Year))
            .WithMessage(_ => $"Rok założenia musi mieścić się w zakresie 1800–{DateTime.UtcNow.Year}.");
        RuleFor(x => x.CountryId).Id();
        RuleFor(x => x.HomeStadiumId).OptionalId();
    }
}

public sealed class PersonValidator : AbstractValidator<PersonInput>
{
    public PersonValidator()
    {
        RuleFor(x => x.FirstName).PersonName();
        RuleFor(x => x.LastName).PersonName();
        RuleFor(x => x.BirthDate).NotInFuture();
        RuleFor(x => x.CountryId).Id();
    }
}

public sealed class RefereeValidator : AbstractValidator<RefereeInput>
{
    public RefereeValidator()
    {
        RuleFor(x => x.FirstName).PersonName();
        RuleFor(x => x.LastName).PersonName();
        RuleFor(x => x.CountryId).Id();
    }
}

// ---------- endpointy ----------

public static class BaseResourceEndpoints
{
    private const string CountryMissing = "Wskazany kraj nie istnieje.";

    public static void MapBaseResources(this IEndpointRouteBuilder api)
    {
        api.MapResource("/countries", "Kraje", new Resource<Country, CountryInput, CountryDto>
        {
            NotFoundMessage = "Nie znaleziono kraju w wybranej bazie.",
            Project = _ => c => new CountryDto(c.Id.ToString(), c.Name, c.IsoCode),
            List = new ListSpec<Country>()
                .SearchIn(c => c.Name, c => c.IsoCode)
                .SortBy("name", c => c.Name),
            Apply = async ctx =>
            {
                var iso = ctx.Input.IsoCode!;
                if (await ctx.Db.Countries.AnyAsync(c => c.IsoCode == iso && c.Id != ctx.Entity.Id, ctx.Ct))
                    throw ApiException.Conflict(ErrorCodes.Conflict, "Kraj o tym kodzie już istnieje.", "isoCode");
                ctx.Entity.Name = ctx.Input.Name!;
                ctx.Entity.IsoCode = iso;
            },
        });

        api.MapResource("/competitions", "Rozgrywki", new Resource<Competition, CompetitionInput, CompetitionDto>
        {
            NotFoundMessage = "Nie znaleziono rozgrywek w wybranej bazie.",
            Project = _ => c => new CompetitionDto(c.Id.ToString(), c.Name, c.CountryId.ToString(), c.Tier),
            List = new ListSpec<Competition>()
                .SearchIn(c => c.Name)
                .SortBy("name", c => c.Name)
                .SortBy("tier", c => c.Tier)
                .Filter("countryId", ListFilter<Competition>.ById((q, id, _) => q.Where(c => c.CountryId == id))),
            Apply = async ctx =>
            {
                var country = await ctx.Checks.RequireAsync<Country>(ctx.Input.CountryId!, "countryId", CountryMissing);
                ctx.Checks.ThrowIfAny();
                ctx.Entity.Name = ctx.Input.Name!;
                ctx.Entity.CountryId = country;
                ctx.Entity.Tier = ctx.Input.Tier!.Value;
            },
        });

        api.MapResource("/seasons", "Sezony", new Resource<Season, SeasonInput, SeasonDto>
        {
            NotFoundMessage = "Nie znaleziono sezonu w wybranej bazie.",
            Project = _ => s => new SeasonDto(s.Id.ToString(), s.Name, s.StartDate, s.EndDate),
            List = new ListSpec<Season>()
                .SearchIn(s => s.Name)
                .SortBy("name", s => s.Name)
                .SortBy("startDate", s => s.StartDate),
            Apply = ctx =>
            {
                ctx.Entity.Name = ctx.Input.Name!;
                ctx.Entity.StartDate = ctx.Input.StartDate!.Value;
                ctx.Entity.EndDate = ctx.Input.EndDate!.Value;
                return Task.CompletedTask;
            },
        });

        api.MapResource("/leagues", "Ligi", new Resource<League, LeagueInput, LeagueDto>
        {
            NotFoundMessage = "Nie znaleziono edycji ligi w wybranej bazie.",
            Project = _ => l => new LeagueDto(l.Id.ToString(), l.CompetitionId.ToString(), l.SeasonId.ToString(), l.Name),
            List = new ListSpec<League>()
                .SearchIn(l => l.Name)
                .SortBy("name", l => l.Name)
                .Filter("competitionId", ListFilter<League>.ById((q, id, _) => q.Where(l => l.CompetitionId == id)))
                .Filter("seasonId", ListFilter<League>.ById((q, id, _) => q.Where(l => l.SeasonId == id))),
            Apply = async ctx =>
            {
                var competition = await ctx.Checks.RequireAsync<Competition>(ctx.Input.CompetitionId!, "competitionId", "Wskazane rozgrywki nie istnieją.");
                var season = await ctx.Checks.RequireAsync<Season>(ctx.Input.SeasonId!, "seasonId", "Wskazany sezon nie istnieje.");
                ctx.Checks.ThrowIfAny();
                if (await ctx.Db.Leagues.AnyAsync(l => l.CompetitionId == competition && l.SeasonId == season && l.Id != ctx.Entity.Id, ctx.Ct))
                    throw ApiException.Conflict(ErrorCodes.Conflict, "Te rozgrywki mają już edycję w tym sezonie.", "seasonId");
                ctx.Entity.CompetitionId = competition;
                ctx.Entity.SeasonId = season;
                ctx.Entity.Name = ctx.Input.Name!;
            },
        });

        api.MapResource("/stadiums", "Stadiony", new Resource<Stadium, StadiumInput, StadiumDto>
        {
            NotFoundMessage = "Nie znaleziono stadionu w wybranej bazie.",
            Project = _ => s => new StadiumDto(s.Id.ToString(), s.Name, s.City, s.Capacity, s.CountryId.ToString()),
            List = new ListSpec<Stadium>()
                .SearchIn(s => s.Name, s => s.City)
                .SortBy("name", s => s.Name)
                .SortBy("city", s => s.City)
                .SortBy("capacity", s => s.Capacity)
                .Filter("countryId", ListFilter<Stadium>.ById((q, id, _) => q.Where(s => s.CountryId == id))),
            Apply = async ctx =>
            {
                var country = await ctx.Checks.RequireAsync<Country>(ctx.Input.CountryId!, "countryId", CountryMissing);
                ctx.Checks.ThrowIfAny();
                ctx.Entity.Name = ctx.Input.Name!;
                ctx.Entity.City = ctx.Input.City!;
                ctx.Entity.Capacity = ctx.Input.Capacity;
                ctx.Entity.CountryId = country;
            },
        });

        api.MapResource("/teams", "Drużyny", TeamResource);

        api.MapResource("/players", "Zawodnicy", new Resource<Player, PersonInput, PersonDto>
        {
            NotFoundMessage = "Nie znaleziono zawodnika w wybranej bazie.",
            Project = _ => p => new PersonDto(p.Id.ToString(), p.FirstName, p.LastName, p.BirthDate, p.CountryId.ToString()),
            List = new ListSpec<Player>()
                .SearchIn(p => p.FirstName, p => p.LastName)
                .SortBy("lastName", p => p.LastName)
                .SortBy("firstName", p => p.FirstName)
                .Filter("countryId", ListFilter<Player>.ById((q, id, _) => q.Where(p => p.CountryId == id)))
                // Drużyna zawodnika to drużyna jego kontraktu obowiązującego w dniu zapytania.
                .Filter("teamId", ListFilter<Player>.ById((q, id, db) =>
                {
                    var today = DateOnly.FromDateTime(DateTime.UtcNow);
                    return q.Where(p => db.Contracts.Any(c => c.PlayerId == p.Id && c.TeamId == id
                        && c.StartDate <= today && (c.EndDate == null || c.EndDate >= today)));
                })),
            Apply = async ctx =>
            {
                var country = await ctx.Checks.RequireAsync<Country>(ctx.Input.CountryId!, "countryId", CountryMissing);
                ctx.Checks.ThrowIfAny();
                ctx.Entity.FirstName = ctx.Input.FirstName!;
                ctx.Entity.LastName = ctx.Input.LastName!;
                ctx.Entity.BirthDate = ctx.Input.BirthDate!.Value;
                ctx.Entity.CountryId = country;
            },
        });

        api.MapResource("/coaches", "Trenerzy", new Resource<Coach, PersonInput, PersonDto>
        {
            NotFoundMessage = "Nie znaleziono trenera w wybranej bazie.",
            Project = _ => p => new PersonDto(p.Id.ToString(), p.FirstName, p.LastName, p.BirthDate, p.CountryId.ToString()),
            List = new ListSpec<Coach>()
                .SearchIn(p => p.FirstName, p => p.LastName)
                .SortBy("lastName", p => p.LastName)
                .SortBy("firstName", p => p.FirstName)
                .Filter("countryId", ListFilter<Coach>.ById((q, id, _) => q.Where(p => p.CountryId == id)))
                .Filter("teamId", ListFilter<Coach>.ById((q, id, db) =>
                {
                    var today = DateOnly.FromDateTime(DateTime.UtcNow);
                    return q.Where(p => db.Employments.Any(e => e.CoachId == p.Id && e.TeamId == id
                        && e.StartDate <= today && (e.EndDate == null || e.EndDate >= today)));
                })),
            Apply = async ctx =>
            {
                var country = await ctx.Checks.RequireAsync<Country>(ctx.Input.CountryId!, "countryId", CountryMissing);
                ctx.Checks.ThrowIfAny();
                ctx.Entity.FirstName = ctx.Input.FirstName!;
                ctx.Entity.LastName = ctx.Input.LastName!;
                ctx.Entity.BirthDate = ctx.Input.BirthDate!.Value;
                ctx.Entity.CountryId = country;
            },
        });

        api.MapResource("/referees", "Sędziowie", new Resource<Referee, RefereeInput, RefereeDto>
        {
            NotFoundMessage = "Nie znaleziono sędziego w wybranej bazie.",
            Project = _ => r => new RefereeDto(r.Id.ToString(), r.FirstName, r.LastName, r.CountryId.ToString()),
            List = new ListSpec<Referee>()
                .SearchIn(r => r.FirstName, r => r.LastName)
                .SortBy("lastName", r => r.LastName)
                .SortBy("firstName", r => r.FirstName)
                .Filter("countryId", ListFilter<Referee>.ById((q, id, _) => q.Where(r => r.CountryId == id))),
            Apply = async ctx =>
            {
                var country = await ctx.Checks.RequireAsync<Country>(ctx.Input.CountryId!, "countryId", CountryMissing);
                ctx.Checks.ThrowIfAny();
                ctx.Entity.FirstName = ctx.Input.FirstName!;
                ctx.Entity.LastName = ctx.Input.LastName!;
                ctx.Entity.CountryId = country;
            },
        });
    }

    public static System.Linq.Expressions.Expression<Func<Team, TeamDto>> TeamProjection =>
        t => new TeamDto(t.Id.ToString(), t.Name, t.City, t.FoundedYear, t.CountryId.ToString(),
            t.HomeStadiumId == null ? null : t.HomeStadiumId.ToString());

    private static Resource<Team, TeamInput, TeamDto> TeamResource => new()
    {
        NotFoundMessage = "Nie znaleziono drużyny w wybranej bazie.",
        Project = _ => TeamProjection,
        List = new ListSpec<Team>()
            .SearchIn(t => t.Name, t => t.City)
            .SortBy("name", t => t.Name)
            .SortBy("city", t => t.City)
            .SortBy("foundedYear", t => t.FoundedYear)
            .Filter("countryId", ListFilter<Team>.ById((q, id, _) => q.Where(t => t.CountryId == id)))
            .Filter("leagueId", ListFilter<Team>.ById((q, id, db) =>
                q.Where(t => db.LeagueTeams.Any(lt => lt.LeagueId == id && lt.TeamId == t.Id)))),
        Apply = async ctx =>
        {
            var country = await ctx.Checks.RequireAsync<Country>(ctx.Input.CountryId!, "countryId", CountryMissing);
            var stadium = await ctx.Checks.OptionalAsync<Stadium>(ctx.Input.HomeStadiumId, "homeStadiumId", "Wskazany stadion nie istnieje.");
            ctx.Checks.ThrowIfAny();
            ctx.Entity.Name = ctx.Input.Name!;
            ctx.Entity.City = ctx.Input.City!;
            ctx.Entity.FoundedYear = ctx.Input.FoundedYear!.Value;
            ctx.Entity.CountryId = country;
            ctx.Entity.HomeStadiumId = stadium;
        },
    };
}
