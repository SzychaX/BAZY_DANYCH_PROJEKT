using System.Net.Sockets;
using System.Text.Json;
using System.Text.RegularExpressions;
using Football.Relational.Infrastructure;
using Microsoft.AspNetCore.Diagnostics;
using Npgsql;

namespace Football.Relational.Api.Http;

/// <summary>
/// Zamienia wyjątki na odpowiedzi w formacie kontraktu. Do klienta nie trafiają
/// szczegóły techniczne ani dane połączenia, pełny wyjątek idzie tylko do logów.
/// </summary>
public sealed partial class ErrorHandler(ILogger<ErrorHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        if (exception is OperationCanceledException && context.RequestAborted.IsCancellationRequested)
            return true; // klient przerwał żądanie, nie ma komu odpowiedzieć

        var (status, body) = Translate(context, exception);
        if (status >= 500) logger.LogError(exception, "Błąd przetwarzania {Method} {Path}", context.Request.Method, context.Request.Path);
        else logger.LogDebug(exception, "Odrzucone żądanie: {Code}", body.Code);

        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(body, ct);
        return true;
    }

    private static (int Status, ApiErrorBody Body) Translate(HttpContext context, Exception exception)
    {
        if (exception is ApiException api) return (api.Status, api.ToBody());
        if (exception is BadHttpRequestException bad) return FromBadRequest(bad);
        if (FindPostgresError(exception) is { } pg) return FromPostgres(context, pg);
        if (IsDatabaseUnavailable(exception))
            return (StatusCodes.Status503ServiceUnavailable, Body(ErrorCodes.ServiceUnavailable,
                "Baza danych jest chwilowo niedostępna. Spróbuj ponownie później."));
        return (StatusCodes.Status500InternalServerError, Body(ErrorCodes.InternalError,
            "Wystąpił nieoczekiwany błąd serwera."));
    }

    private static (int, ApiErrorBody) FromBadRequest(BadHttpRequestException bad)
    {
        if (bad.StatusCode == StatusCodes.Status415UnsupportedMediaType)
            return (415, Body(ErrorCodes.UnsupportedMediaType, "Treść żądania musi mieć typ application/json."));

        var errors = new Dictionary<string, string[]>();
        if (bad.InnerException is JsonException json)
        {
            var missing = MissingPropertiesPattern().Match(json.Message);
            if (missing.Success)
            {
                foreach (Match name in QuotedNamePattern().Matches(missing.Value))
                    errors[name.Groups[1].Value] = ["Pole jest wymagane."];
            }
            else if (json.Path is { Length: > 2 } path && path.StartsWith("$.", StringComparison.Ordinal))
            {
                errors[path[2..]] = [json.Message.Contains("could not be mapped", StringComparison.Ordinal)
                    ? "Nieznane pole."
                    : "Nieprawidłowy format wartości."];
            }
        }
        return (StatusCodes.Status400BadRequest, new ApiErrorBody(ErrorCodes.ValidationError,
            errors.Count > 0 ? "Sprawdź wprowadzone dane." : "Nieprawidłowy format danych żądania.", errors));
    }

    private static (int, ApiErrorBody) FromPostgres(HttpContext context, PostgresException pg)
    {
        var isDelete = HttpMethods.IsDelete(context.Request.Method);
        switch (pg.SqlState)
        {
            case PostgresErrorCodes.UniqueViolation:
                if (pg.ConstraintName is { } name && DbConstraints.UniqueFields.TryGetValue(name, out var unique))
                    return (409, new ApiErrorBody(ErrorCodes.Conflict, unique.Message,
                        new Dictionary<string, string[]> { [unique.Field] = [unique.Message] }));
                return (409, Body(ErrorCodes.Conflict, "Taki rekord już istnieje."));

            case PostgresErrorCodes.ForeignKeyViolation when isDelete:
                return (409, Body(ErrorCodes.InUse, "Rekord jest powiązany z innymi danymi i nie może zostać usunięty."));

            case PostgresErrorCodes.ForeignKeyViolation:
                return (400, Body(ErrorCodes.ValidationError, "Wskazany powiązany rekord nie istnieje albo nie pasuje do pozostałych danych."));

            case PostgresErrorCodes.ExclusionViolation when pg.ConstraintName == DbConstraints.ContractOverlap:
                return (409, new ApiErrorBody(ErrorCodes.ContractOverlap, ContractOverlapMessage,
                    new Dictionary<string, string[]> { ["startDate"] = [ContractOverlapMessage] }));

            case PostgresErrorCodes.CheckViolation:
            case PostgresErrorCodes.NotNullViolation:
            case PostgresErrorCodes.StringDataRightTruncation:
            case PostgresErrorCodes.NumericValueOutOfRange:
                return (400, Body(ErrorCodes.ValidationError, "Dane nie spełniają reguł bazy danych."));

            default:
                return IsUnavailableState(pg.SqlState)
                    ? (503, Body(ErrorCodes.ServiceUnavailable, "Baza danych jest chwilowo niedostępna. Spróbuj ponownie później."))
                    : (500, Body(ErrorCodes.InternalError, "Wystąpił nieoczekiwany błąd serwera."));
        }
    }

    public const string ContractOverlapMessage = "Okres kontraktu nakłada się na inny kontrakt tego zawodnika.";

    private static PostgresException? FindPostgresError(Exception exception)
    {
        for (var e = exception; e is not null; e = e.InnerException)
            if (e is PostgresException pg) return pg;
        return null;
    }

    private static bool IsDatabaseUnavailable(Exception exception)
    {
        for (var e = exception; e is not null; e = e.InnerException)
            if (e is NpgsqlException or SocketException or TimeoutException) return true;
        return false;
    }

    // 08xxx: błędy połączenia, 57P0x: zamykanie serwera, 53xxx: brak zasobów.
    private static bool IsUnavailableState(string state) =>
        state.StartsWith("08", StringComparison.Ordinal) || state.StartsWith("57P", StringComparison.Ordinal)
        || state.StartsWith("53", StringComparison.Ordinal);

    private static ApiErrorBody Body(string code, string message) => new(code, message, ApiErrorBody.NoFieldErrors);

    [GeneratedRegex("missing required properties including: (.*)$", RegexOptions.Multiline)]
    private static partial Regex MissingPropertiesPattern();

    [GeneratedRegex("'([^']+)'")]
    private static partial Regex QuotedNamePattern();
}

public static class StatusCodeBodies
{
    /// <summary>Puste odpowiedzi błędów (np. nieznany endpoint) też dostają treść w formacie kontraktu.</summary>
    public static async Task WriteAsync(StatusCodeContext context)
    {
        var response = context.HttpContext.Response;
        if (response.HasStarted || response.ContentLength > 0) return;
        ApiErrorBody? body = response.StatusCode switch
        {
            400 => new(ErrorCodes.ValidationError, "Nieprawidłowy format danych żądania.", ApiErrorBody.NoFieldErrors),
            404 => new(ErrorCodes.NotFound, "Endpoint nie istnieje.", ApiErrorBody.NoFieldErrors),
            405 => new(ErrorCodes.MethodNotAllowed, "Ta metoda HTTP nie jest obsługiwana dla tego adresu.", ApiErrorBody.NoFieldErrors),
            415 => new(ErrorCodes.UnsupportedMediaType, "Treść żądania musi mieć typ application/json.", ApiErrorBody.NoFieldErrors),
            _ => null,
        };
        if (body is not null) await response.WriteAsJsonAsync(body);
    }
}
