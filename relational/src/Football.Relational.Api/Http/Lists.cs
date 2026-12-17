using System.Globalization;
using System.Linq.Expressions;
using Football.Relational.Domain;
using Football.Relational.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;

namespace Football.Relational.Api.Http;

public sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);

/// <summary>Listy zagnieżdżone i raporty: kontrakt nie opisuje dla nich stronicowania.</summary>
public sealed record ItemsResponse<T>(IReadOnlyList<T> Items);

/// <summary>Zweryfikowane parametry listy: page, pageSize, search, sort, direction i filtry.</summary>
public sealed record ListQuery(
    int Page,
    int PageSize,
    string? Search,
    string Sort,
    bool Descending,
    IReadOnlyDictionary<string, string> Filters)
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;
}

/// <summary>Filtr listy: sprawdza wartość parametru i zawęża zapytanie.</summary>
public sealed record ListFilter<T>(
    Func<string, bool> IsValid,
    string InvalidMessage,
    Func<IQueryable<T>, string, FootballDbContext, IQueryable<T>> Apply)
{
    public static ListFilter<T> ById(Func<IQueryable<T>, long, FootballDbContext, IQueryable<T>> apply) =>
        new(Ids.IsValid, "Nieprawidłowy identyfikator.", (q, value, db) => apply(q, Ids.Parse(value), db));

    public static ListFilter<T> OneOf(IEnumerable<string> allowed, Func<IQueryable<T>, string, IQueryable<T>> apply)
    {
        var set = allowed.ToHashSet(StringComparer.Ordinal);
        return new(set.Contains, $"Dozwolone wartości: {string.Join(", ", set)}.", (q, value, _) => apply(q, value));
    }
}

/// <summary>
/// Dozwolone pola wyszukiwania, sortowania i filtry jednej listy (kontrakt, sekcja 6).
/// Pierwsze pole sortowania jest domyślne, a identyfikator zawsze stabilizuje kolejność.
/// </summary>
public sealed class ListSpec<T> where T : class, IEntity
{
    private readonly List<(string Name, Func<IQueryable<T>, bool, IOrderedQueryable<T>> Order)> _sorts = [];
    private readonly List<Expression<Func<T, string>>> _searchFields = [];
    private readonly Dictionary<string, ListFilter<T>> _filters = new(StringComparer.Ordinal);

    public ListSpec<T> SearchIn(params Expression<Func<T, string>>[] fields)
    {
        _searchFields.AddRange(fields);
        return this;
    }

    public ListSpec<T> SortBy<TKey>(string name, Expression<Func<T, TKey>> key)
    {
        _sorts.Add((name, (q, desc) => desc ? q.OrderByDescending(key) : q.OrderBy(key)));
        return this;
    }

    public ListSpec<T> Filter(string name, ListFilter<T> filter)
    {
        _filters[name] = filter;
        return this;
    }

    public ListQuery Parse(IQueryCollection query)
    {
        var errors = new Dictionary<string, string[]>();
        var page = ParseInt(query, "page", 1, 1, int.MaxValue, errors);
        var pageSize = ParseInt(query, "pageSize", ListQuery.DefaultPageSize, 1, ListQuery.MaxPageSize, errors);

        string? search = null;
        if (query.TryGetValue("search", out var searchValue))
        {
            if (_searchFields.Count == 0) errors["search"] = ["Ta lista nie obsługuje wyszukiwania."];
            else search = string.IsNullOrWhiteSpace(searchValue) ? null : searchValue.ToString().Trim();
        }

        var sort = _sorts[0].Name;
        if (query.TryGetValue("sort", out var sortValue))
        {
            if (_sorts.Any(s => s.Name == sortValue)) sort = sortValue.ToString();
            else errors["sort"] = [$"Dozwolone pola sortowania: {string.Join(", ", _sorts.Select(s => s.Name))}."];
        }

        var descending = false;
        if (query.TryGetValue("direction", out var direction))
        {
            if (direction == "desc") descending = true;
            else if (direction != "asc") errors["direction"] = ["Dozwolone wartości: asc, desc."];
        }

        var filters = new Dictionary<string, string>();
        foreach (var (name, filter) in _filters)
        {
            if (!query.TryGetValue(name, out var value)) continue;
            if (filter.IsValid(value.ToString())) filters[name] = value.ToString();
            else errors[name] = [filter.InvalidMessage];
        }

        if (errors.Count > 0) throw ApiException.Validation(errors);
        return new ListQuery(page, pageSize, search, sort, descending, filters);
    }

    public IQueryable<T> Where(IQueryable<T> source, ListQuery query, FootballDbContext db)
    {
        foreach (var (name, value) in query.Filters) source = _filters[name].Apply(source, value, db);
        if (query.Search is { } search) source = source.Where(BuildSearch(search));
        return source;
    }

    public IQueryable<T> Order(IQueryable<T> source, ListQuery query) =>
        _sorts.First(s => s.Name == query.Sort).Order(source, query.Descending).ThenBy(x => x.Id);

    /// <summary>Fragment tekstu bez rozróżniania wielkości liter (ILIKE) w dowolnym z pól.</summary>
    private Expression<Func<T, bool>> BuildSearch(string search)
    {
        var pattern = "%" + search.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_") + "%";
        var parameter = Expression.Parameter(typeof(T), "x");
        var ilike = typeof(NpgsqlDbFunctionsExtensions).GetMethod(
            nameof(NpgsqlDbFunctionsExtensions.ILike),
            [typeof(DbFunctions), typeof(string), typeof(string), typeof(string)])!;

        Expression? body = null;
        foreach (var field in _searchFields)
        {
            var value = ReplacingExpressionVisitor.Replace(field.Parameters[0], parameter, field.Body);
            var call = Expression.Call(ilike, Expression.Constant(EF.Functions), value,
                Expression.Constant(pattern), Expression.Constant(@"\"));
            body = body is null ? call : Expression.OrElse(body, call);
        }
        return Expression.Lambda<Func<T, bool>>(body!, parameter);
    }

    private static int ParseInt(IQueryCollection query, string name, int fallback, int min, int max,
        Dictionary<string, string[]> errors)
    {
        if (!query.TryGetValue(name, out var raw)) return fallback;
        if (int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value >= min && value <= max)
            return value;
        errors[name] = [max == int.MaxValue ? $"Wartość musi być liczbą całkowitą nie mniejszą niż {min}." : $"Wartość musi być liczbą całkowitą od {min} do {max}."];
        return fallback;
    }
}
