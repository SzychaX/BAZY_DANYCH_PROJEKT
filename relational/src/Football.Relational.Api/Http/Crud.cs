using System.Linq.Expressions;
using Football.Relational.Domain;
using Football.Relational.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Football.Relational.Api.Http;

/// <summary>Zbiera błędy pól, w tym te, które wymagają zapytań do bazy (istnienie powiązań).</summary>
public sealed class Checks(FootballDbContext db, CancellationToken ct)
{
    private readonly Dictionary<string, List<string>> _errors = new(StringComparer.Ordinal);

    public void Add(string field, string message)
    {
        if (!_errors.TryGetValue(field, out var list)) _errors[field] = list = [];
        list.Add(message);
    }

    public bool Has(string field) => _errors.ContainsKey(field);

    public async Task<long> RequireAsync<T>(string id, string field, string message) where T : class, IEntity
    {
        var value = Ids.Parse(id);
        if (!await db.Set<T>().AnyAsync(x => x.Id == value, ct)) Add(field, message);
        return value;
    }

    public async Task<long?> OptionalAsync<T>(string? id, string field, string message) where T : class, IEntity =>
        id is null ? null : await RequireAsync<T>(id, field, message);

    public void ThrowIfAny()
    {
        if (_errors.Count > 0)
            throw ApiException.Validation(_errors.ToDictionary(e => e.Key, e => e.Value.ToArray()));
    }
}

/// <summary>Kontekst zapisu jednego rekordu: wejście po walidacji, rekord docelowy i rodzic.</summary>
public sealed class ApplyContext<TInput, TEntity>(
    FootballDbContext db, TInput input, TEntity entity, long parentId, bool isNew, CancellationToken ct)
{
    public FootballDbContext Db { get; } = db;
    public TInput Input { get; } = input;
    public TEntity Entity { get; } = entity;
    /// <summary>Identyfikator rodzica dla zasobów zagnieżdżonych, 0 dla zasobów głównych.</summary>
    public long ParentId { get; } = parentId;
    public bool IsNew { get; } = isNew;
    public CancellationToken Ct { get; } = ct;
    public Checks Checks { get; } = new(db, ct);
}

/// <summary>Opis zasobu: jak go przepisać z wejścia, jak pokazać i jak listować.</summary>
public sealed class Resource<TEntity, TInput, TOutput>
    where TEntity : class, IEntity, new()
    where TInput : class
{
    public required string NotFoundMessage { get; init; }
    /// <summary>Projekcja do DTO wykonywana w SQL. Dostaje kontekst, żeby sięgać do widoków.</summary>
    public required Func<FootballDbContext, Expression<Func<TEntity, TOutput>>> Project { get; init; }
    /// <summary>Sprawdza powiązania i przepisuje pola. Zgłasza ApiException przy błędach.</summary>
    public required Func<ApplyContext<TInput, TEntity>, Task> Apply { get; init; }
    /// <summary>Dodatkowe dane ładowane przed edycją, np. kolekcje.</summary>
    public Func<IQueryable<TEntity>, IQueryable<TEntity>> LoadForUpdate { get; init; } = q => q;

    // Zasób główny (stronicowana lista)
    public ListSpec<TEntity>? List { get; init; }

    // Zasób zagnieżdżony (lista {items} w obrębie rodzica)
    public Expression<Func<TEntity, long>>? ParentKey { get; init; }
    public Func<FootballDbContext, long, CancellationToken, Task<bool>>? ParentExists { get; init; }
    public string ParentNotFoundMessage { get; init; } = "Nie znaleziono zasobu nadrzędnego w wybranej bazie.";
    public Action<TEntity, long>? SetParent { get; init; }
    public Func<IQueryable<TEntity>, IOrderedQueryable<TEntity>>? NestedOrder { get; init; }
}

public static class CrudEndpoints
{
    /// <summary>GET i POST na kolekcji oraz GET, PUT i DELETE na /{id}, ze stronicowaną listą.</summary>
    public static RouteGroupBuilder MapResource<TEntity, TInput, TOutput>(
        this IEndpointRouteBuilder app, string path, string tag, Resource<TEntity, TInput, TOutput> resource)
        where TEntity : class, IEntity, new()
        where TInput : class
    {
        var spec = resource.List ?? throw new InvalidOperationException("Zasób główny wymaga ListSpec.");
        var group = app.MapGroup(path).WithTags(tag);

        group.MapGet("/", async (HttpRequest request, FootballDbContext db, CancellationToken ct) =>
        {
            var query = spec.Parse(request.Query);
            var filtered = spec.Where(db.Set<TEntity>().AsNoTracking(), query, db);
            var total = await filtered.CountAsync(ct);
            var items = await spec.Order(filtered, query)
                .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
                .Select(resource.Project(db)).ToListAsync(ct);
            return new PagedResponse<TOutput>(items, query.Page, query.PageSize, total);
        });

        MapItemEndpoints(group, resource, nested: false);
        return group;
    }

    /// <summary>Zasób zagnieżdżony pod rodzicem, np. /players/{parentId}/contracts.</summary>
    public static RouteGroupBuilder MapNestedResource<TEntity, TInput, TOutput>(
        this IEndpointRouteBuilder app, string path, string tag, Resource<TEntity, TInput, TOutput> resource)
        where TEntity : class, IEntity, new()
        where TInput : class
    {
        if (resource.ParentKey is null || resource.ParentExists is null || resource.SetParent is null || resource.NestedOrder is null)
            throw new InvalidOperationException("Zasób zagnieżdżony wymaga opisu rodzica.");
        var group = app.MapGroup(path).WithTags(tag);

        group.MapGet("/", async (string parentId, FootballDbContext db, CancellationToken ct) =>
        {
            var parent = await RequireParentAsync(resource, parentId, db, ct);
            var items = await resource.NestedOrder(db.Set<TEntity>().AsNoTracking().Where(ByParent(resource, parent)))
                .ThenBy(x => x.Id).Select(resource.Project(db)).ToListAsync(ct);
            return new ItemsResponse<TOutput>(items);
        });

        MapItemEndpoints(group, resource, nested: true);
        return group;
    }

    private static void MapItemEndpoints<TEntity, TInput, TOutput>(
        RouteGroupBuilder group, Resource<TEntity, TInput, TOutput> resource, bool nested)
        where TEntity : class, IEntity, new()
        where TInput : class
    {
        group.MapGet("/{id}", async (HttpContext http, string id, FootballDbContext db, CancellationToken ct) =>
        {
            var key = Ids.FromRoute(id, resource.NotFoundMessage);
            var parent = nested ? await RequireParentAsync(resource, RouteParent(http), db, ct) : 0;
            return await ProjectOneAsync(resource, Scope(resource, db.Set<TEntity>().AsNoTracking(), parent, nested), key, db, ct)
                ?? throw ApiException.NotFound(resource.NotFoundMessage);
        });

        group.MapPost("/", async (HttpContext http, TInput input, FootballDbContext db, CancellationToken ct) =>
        {
            var parent = nested ? await RequireParentAsync(resource, RouteParent(http), db, ct) : 0;
            var entity = new TEntity();
            if (nested) resource.SetParent!(entity, parent);
            await resource.Apply(new ApplyContext<TInput, TEntity>(db, input, entity, parent, isNew: true, ct));
            db.Add(entity);
            await db.SaveChangesAsync(ct);

            var dto = await ProjectOneAsync(resource, db.Set<TEntity>().AsNoTracking(), entity.Id, db, ct);
            var location = $"{http.Request.PathBase}{http.Request.Path.Value!.TrimEnd('/')}/{Ids.Format(entity.Id)}";
            return Results.Created(location, dto);
        }).AddEndpointFilter<ValidationFilter<TInput>>();

        group.MapPut("/{id}", async (HttpContext http, string id, TInput input, FootballDbContext db, CancellationToken ct) =>
        {
            var key = Ids.FromRoute(id, resource.NotFoundMessage);
            var parent = nested ? await RequireParentAsync(resource, RouteParent(http), db, ct) : 0;
            var entity = await resource.LoadForUpdate(Scope(resource, db.Set<TEntity>(), parent, nested))
                .FirstOrDefaultAsync(x => x.Id == key, ct) ?? throw ApiException.NotFound(resource.NotFoundMessage);
            await resource.Apply(new ApplyContext<TInput, TEntity>(db, input, entity, parent, isNew: false, ct));
            await db.SaveChangesAsync(ct);
            return await ProjectOneAsync(resource, db.Set<TEntity>().AsNoTracking(), key, db, ct);
        }).AddEndpointFilter<ValidationFilter<TInput>>();

        group.MapDelete("/{id}", async (HttpContext http, string id, FootballDbContext db, CancellationToken ct) =>
        {
            var key = Ids.FromRoute(id, resource.NotFoundMessage);
            var parent = nested ? await RequireParentAsync(resource, RouteParent(http), db, ct) : 0;
            // Powiązania chronią klucze obce ON DELETE RESTRICT: naruszenie zamienia się w 409.
            var deleted = await Scope(resource, db.Set<TEntity>(), parent, nested)
                .Where(x => x.Id == key).ExecuteDeleteAsync(ct);
            return deleted == 0 ? throw ApiException.NotFound(resource.NotFoundMessage) : Results.NoContent();
        });
    }

    private static string RouteParent(HttpContext http) => (string)http.Request.RouteValues["parentId"]!;

    private static async Task<long> RequireParentAsync<TEntity, TInput, TOutput>(
        Resource<TEntity, TInput, TOutput> resource, string parentId, FootballDbContext db, CancellationToken ct)
        where TEntity : class, IEntity, new()
        where TInput : class
    {
        var parent = Ids.FromRoute(parentId, resource.ParentNotFoundMessage);
        return await resource.ParentExists!(db, parent, ct) ? parent : throw ApiException.NotFound(resource.ParentNotFoundMessage);
    }

    private static IQueryable<TEntity> Scope<TEntity, TInput, TOutput>(
        Resource<TEntity, TInput, TOutput> resource, IQueryable<TEntity> source, long parent, bool nested)
        where TEntity : class, IEntity, new()
        where TInput : class =>
        nested ? source.Where(ByParent(resource, parent)) : source;

    private static Expression<Func<TEntity, bool>> ByParent<TEntity, TInput, TOutput>(
        Resource<TEntity, TInput, TOutput> resource, long parent)
        where TEntity : class, IEntity, new()
        where TInput : class
    {
        var key = resource.ParentKey!;
        // Wartość z pola obiektu, a nie stała, żeby EF wysłał ją jako parametr zapytania.
        var value = Expression.Field(Expression.Constant(new ParentValue(parent)), nameof(ParentValue.Value));
        return Expression.Lambda<Func<TEntity, bool>>(Expression.Equal(key.Body, value), key.Parameters);
    }

    private sealed class ParentValue(long value)
    {
        public readonly long Value = value;
    }

    private static Task<TOutput?> ProjectOneAsync<TEntity, TInput, TOutput>(
        Resource<TEntity, TInput, TOutput> resource, IQueryable<TEntity> source, long id,
        FootballDbContext db, CancellationToken ct)
        where TEntity : class, IEntity, new()
        where TInput : class =>
        source.Where(x => x.Id == id).Select(resource.Project(db)).FirstOrDefaultAsync(ct);
}
