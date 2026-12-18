namespace Football.Relational.Api.Http;

/// <summary>Stabilne kody błędów. Klient opiera się na nich, a treść message może się zmieniać.</summary>
public static class ErrorCodes
{
    public const string ValidationError = "validation_error";
    public const string NotFound = "not_found";
    public const string Conflict = "conflict";
    public const string InUse = "in_use";
    public const string ContractOverlap = "contract_overlap";
    public const string MatchHasDetails = "match_has_details";
    public const string MethodNotAllowed = "method_not_allowed";
    public const string UnsupportedMediaType = "unsupported_media_type";
    public const string ServiceUnavailable = "service_unavailable";
    public const string InternalError = "internal_error";
}

/// <summary>Treść odpowiedzi błędu zgodna z kontraktem: code, message i errors (zawsze obiekt).</summary>
public sealed record ApiErrorBody(string Code, string Message, IReadOnlyDictionary<string, string[]> Errors)
{
    public static readonly IReadOnlyDictionary<string, string[]> NoFieldErrors = new Dictionary<string, string[]>();
}

/// <summary>Błąd, który ma trafić do klienta z określonym statusem i komunikatem.</summary>
public sealed class ApiException(
    int status,
    string code,
    string message,
    IReadOnlyDictionary<string, string[]>? errors = null) : Exception(message)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
    public IReadOnlyDictionary<string, string[]> Errors { get; } = errors ?? ApiErrorBody.NoFieldErrors;

    public ApiErrorBody ToBody() => new(Code, Message, Errors);

    public static ApiException NotFound(string message = "Nie znaleziono zasobu w wybranej bazie.") =>
        new(StatusCodes.Status404NotFound, ErrorCodes.NotFound, message);

    public static ApiException Validation(IReadOnlyDictionary<string, string[]> errors) =>
        new(StatusCodes.Status400BadRequest, ErrorCodes.ValidationError, "Sprawdź wprowadzone dane.", errors);

    public static ApiException Validation(string field, string message) =>
        Validation(new Dictionary<string, string[]> { [field] = [message] });

    public static ApiException Conflict(string code, string message, string? field = null) =>
        new(StatusCodes.Status409Conflict, code, message,
            field is null ? null : new Dictionary<string, string[]> { [field] = [message] });
}
