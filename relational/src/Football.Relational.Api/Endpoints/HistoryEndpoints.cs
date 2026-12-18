using FluentValidation;
using Football.Relational.Api.Http;
using Football.Relational.Domain;
using Football.Relational.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Football.Relational.Api.Endpoints;

public sealed record ContractInput(
    string? TeamId, string? Position, DateOnly? StartDate, DateOnly? EndDate,
    int? ShirtNumber, string? Salary, string? Currency);
public sealed record ContractDto(
    string Id, string PlayerId, string TeamId, string Position, DateOnly StartDate, DateOnly? EndDate,
    int? ShirtNumber, string? Salary, string? Currency);

public sealed record TransferInput(
    string? FromTeamId, string? ToTeamId, DateOnly? TransferDate, string? Amount, string? Currency);
public sealed record TransferDto(
    string Id, string PlayerId, string FromTeamId, string ToTeamId, DateOnly TransferDate, string? Amount, string? Currency);

public sealed record InjuryInput(string? Type, DateOnly? StartDate, DateOnly? EndDate, string? Description)
    : INormalizable<InjuryInput>
{
    public InjuryInput Normalize() => this with { Description = Description?.Trim() };
}
public sealed record InjuryDto(string Id, string PlayerId, string Type, DateOnly StartDate, DateOnly? EndDate, string Description);

public sealed record EmploymentInput(string? TeamId, DateOnly? StartDate, DateOnly? EndDate, string? Role);
public sealed record EmploymentDto(string Id, string CoachId, string TeamId, DateOnly StartDate, DateOnly? EndDate, string Role);

public sealed class ContractValidator : AbstractValidator<ContractInput>
{
    public ContractValidator()
    {
        RuleFor(x => x.TeamId).Id();
        RuleFor(x => x.Position).Code(Positions.All);
        RuleFor(x => x.StartDate).Present();
        this.Period(x => x.StartDate, x => x.EndDate);
        RuleFor(x => x.ShirtNumber).InclusiveBetween(1, 99).When(x => x.ShirtNumber is not null)
            .WithMessage("Numer koszulki musi mieścić się w zakresie 1–99.");
        RuleFor(x => x.Salary).Money();
        RuleFor(x => x.Currency).Currency();
        this.AmountWithCurrency(x => x.Salary, x => x.Currency, "salary");
    }
}

public sealed class TransferValidator : AbstractValidator<TransferInput>
{
    public TransferValidator()
    {
        RuleFor(x => x.FromTeamId).Id();
        RuleFor(x => x.ToTeamId).Id()
            .NotEqual(x => x.FromTeamId).When(x => x.FromTeamId is not null)
            .WithMessage("Drużyna docelowa musi być inna niż źródłowa.");
        RuleFor(x => x.TransferDate).Present();
        RuleFor(x => x.Amount).Money();
        RuleFor(x => x.Currency).Currency();
        this.AmountWithCurrency(x => x.Amount, x => x.Currency, "amount");
    }
}

public sealed class InjuryValidator : AbstractValidator<InjuryInput>
{
    public InjuryValidator()
    {
        RuleFor(x => x.Type).Code(InjuryTypes.All);
        RuleFor(x => x.StartDate).Present();
        this.Period(x => x.StartDate, x => x.EndDate);
        RuleFor(x => x.Description).NotNull().WithMessage(Rules.Required)
            .MaximumLength(FootballDbContext.DescriptionLength).WithMessage($"Opis może mieć najwyżej {FootballDbContext.DescriptionLength} znaków.");
    }
}

public sealed class EmploymentValidator : AbstractValidator<EmploymentInput>
{
    public EmploymentValidator()
    {
        RuleFor(x => x.TeamId).Id();
        RuleFor(x => x.StartDate).Present();
        this.Period(x => x.StartDate, x => x.EndDate);
        RuleFor(x => x.Role).Code(CoachRoles.All);
    }
}

public static class HistoryEndpoints
{
    private const string PlayerMissing = "Nie znaleziono zawodnika w wybranej bazie.";
    private const string TeamMissing = "Wskazana drużyna nie istnieje.";

    public static void MapHistories(this IEndpointRouteBuilder api)
    {
        api.MapNestedResource("/players/{parentId}/contracts", "Zawodnicy", new Resource<PlayerContract, ContractInput, ContractDto>
        {
            NotFoundMessage = "Nie znaleziono kontraktu tego zawodnika.",
            ParentNotFoundMessage = PlayerMissing,
            ParentKey = c => c.PlayerId,
            ParentExists = (db, id, ct) => db.Players.AnyAsync(p => p.Id == id, ct),
            SetParent = (c, id) => c.PlayerId = id,
            NestedOrder = q => q.OrderBy(c => c.StartDate),
            Project = _ => c => new ContractDto(c.Id.ToString(), c.PlayerId.ToString(), c.TeamId.ToString(), c.PositionCode,
                c.StartDate, c.EndDate, c.ShirtNumber, Money.Format(c.Salary), c.CurrencyCode),
            Apply = async ctx =>
            {
                var input = ctx.Input;
                var team = await ctx.Checks.RequireAsync<Team>(input.TeamId!, "teamId", TeamMissing);
                ctx.Checks.ThrowIfAny();

                // Okresy są domknięte z obu stron, null oznacza brak końca (to samo wymusza EXCLUDE w bazie).
                var start = input.StartDate!.Value;
                var end = input.EndDate ?? DateOnly.MaxValue;
                var overlaps = await ctx.Db.Contracts.AnyAsync(c => c.PlayerId == ctx.ParentId && c.Id != ctx.Entity.Id
                    && c.StartDate <= end && (c.EndDate == null || c.EndDate >= start), ctx.Ct);
                if (overlaps)
                    throw ApiException.Conflict(ErrorCodes.ContractOverlap, ErrorHandler.ContractOverlapMessage, "startDate");

                ctx.Entity.TeamId = team;
                ctx.Entity.PositionCode = input.Position!;
                ctx.Entity.StartDate = start;
                ctx.Entity.EndDate = input.EndDate;
                ctx.Entity.ShirtNumber = input.ShirtNumber;
                ctx.Entity.Salary = Money.TryParse(input.Salary, out var salary) ? salary : null;
                ctx.Entity.CurrencyCode = input.Currency;
            },
        });

        api.MapNestedResource("/players/{parentId}/transfers", "Zawodnicy", new Resource<Transfer, TransferInput, TransferDto>
        {
            NotFoundMessage = "Nie znaleziono transferu tego zawodnika.",
            ParentNotFoundMessage = PlayerMissing,
            ParentKey = t => t.PlayerId,
            ParentExists = (db, id, ct) => db.Players.AnyAsync(p => p.Id == id, ct),
            SetParent = (t, id) => t.PlayerId = id,
            NestedOrder = q => q.OrderBy(t => t.TransferDate),
            Project = _ => t => new TransferDto(t.Id.ToString(), t.PlayerId.ToString(), t.FromTeamId.ToString(),
                t.ToTeamId.ToString(), t.TransferDate, Money.Format(t.Amount), t.CurrencyCode),
            Apply = async ctx =>
            {
                var input = ctx.Input;
                var from = await ctx.Checks.RequireAsync<Team>(input.FromTeamId!, "fromTeamId", TeamMissing);
                var to = await ctx.Checks.RequireAsync<Team>(input.ToTeamId!, "toTeamId", TeamMissing);
                ctx.Checks.ThrowIfAny();
                ctx.Entity.FromTeamId = from;
                ctx.Entity.ToTeamId = to;
                ctx.Entity.TransferDate = input.TransferDate!.Value;
                ctx.Entity.Amount = Money.TryParse(input.Amount, out var amount) ? amount : null;
                ctx.Entity.CurrencyCode = input.Currency;
            },
        });

        api.MapNestedResource("/players/{parentId}/injuries", "Zawodnicy", new Resource<Injury, InjuryInput, InjuryDto>
        {
            NotFoundMessage = "Nie znaleziono kontuzji tego zawodnika.",
            ParentNotFoundMessage = PlayerMissing,
            ParentKey = i => i.PlayerId,
            ParentExists = (db, id, ct) => db.Players.AnyAsync(p => p.Id == id, ct),
            SetParent = (i, id) => i.PlayerId = id,
            NestedOrder = q => q.OrderBy(i => i.StartDate),
            Project = _ => i => new InjuryDto(i.Id.ToString(), i.PlayerId.ToString(), i.InjuryTypeCode,
                i.StartDate, i.EndDate, i.Description),
            Apply = ctx =>
            {
                ctx.Entity.InjuryTypeCode = ctx.Input.Type!;
                ctx.Entity.StartDate = ctx.Input.StartDate!.Value;
                ctx.Entity.EndDate = ctx.Input.EndDate;
                ctx.Entity.Description = ctx.Input.Description!;
                return Task.CompletedTask;
            },
        });

        api.MapNestedResource("/coaches/{parentId}/employments", "Trenerzy", new Resource<CoachEmployment, EmploymentInput, EmploymentDto>
        {
            NotFoundMessage = "Nie znaleziono zatrudnienia tego trenera.",
            ParentNotFoundMessage = "Nie znaleziono trenera w wybranej bazie.",
            ParentKey = e => e.CoachId,
            ParentExists = (db, id, ct) => db.Coaches.AnyAsync(c => c.Id == id, ct),
            SetParent = (e, id) => e.CoachId = id,
            NestedOrder = q => q.OrderBy(e => e.StartDate),
            Project = _ => e => new EmploymentDto(e.Id.ToString(), e.CoachId.ToString(), e.TeamId.ToString(),
                e.StartDate, e.EndDate, e.RoleCode),
            Apply = async ctx =>
            {
                var team = await ctx.Checks.RequireAsync<Team>(ctx.Input.TeamId!, "teamId", TeamMissing);
                ctx.Checks.ThrowIfAny();
                ctx.Entity.TeamId = team;
                ctx.Entity.StartDate = ctx.Input.StartDate!.Value;
                ctx.Entity.EndDate = ctx.Input.EndDate;
                ctx.Entity.RoleCode = ctx.Input.Role!;
            },
        });

        api.MapGet("/players/{playerId}/statistics", PlayerStatistics.GetAsync).WithTags("Zawodnicy");
    }
}
