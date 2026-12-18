using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation;
using Football.Relational.Api.Endpoints;
using Football.Relational.Api.Http;
using Football.Relational.Infrastructure;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("Football")
    ?? throw new InvalidOperationException("Brak ustawienia ConnectionStrings:Football (zmienna ConnectionStrings__Football).");

builder.Services.AddFootballDatabase(connectionString);
builder.Services.AddValidatorsFromAssemblyContaining<Program>(ServiceLifetime.Singleton);
ValidatorOptions.Global.PropertyNameResolver = (_, member, _) =>
    member is null ? null : JsonNamingPolicy.CamelCase.ConvertName(member.Name);

builder.Services.AddExceptionHandler<ErrorHandler>();
builder.Services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = true);
builder.Services.ConfigureHttpJsonOptions(o =>
{
    // Kontrakt: camelCase, wszystkie pola obecne także z wartością null,
    // a w żądaniach POST i PUT wymagane są wszystkie pola i nie ma pól nieznanych.
    o.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    o.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.Never;
    o.SerializerOptions.RespectRequiredConstructorParameters = true;
    o.SerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
});

builder.Services.AddOpenApi();
builder.Services.AddHealthChecks().AddNpgSql(connectionString, name: "postgres", tags: ["ready"]);

var corsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
if (corsOrigins.Length > 0)
    builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(corsOrigins).AllowAnyHeader().AllowAnyMethod()));

// Za bramką (np. /db/relational/api/v1/...) prefiks trafia w X-Forwarded-Prefix i wraca w nagłówku Location.
var behindProxy = builder.Configuration.GetValue<bool>("ReverseProxy:TrustForwardedHeaders");
if (behindProxy)
{
    builder.Services.Configure<ForwardedHeadersOptions>(o =>
    {
        o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedPrefix;
        o.KnownIPNetworks.Clear(); // ruch przychodzi wyłącznie z sieci wewnętrznej kontenerów
        o.KnownProxies.Clear();
    });
}

var app = builder.Build();

if (args is ["migrate", ..])
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<FootballDbContext>();
    await DatabaseInitializer.MigrateAsync(db, args.Contains("--seed"), app.Logger);
    return;
}

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<FootballDbContext>();
    await DatabaseInitializer.MigrateAsync(db, app.Configuration.GetValue<bool>("Database:SeedDemoData"), app.Logger);
}

if (behindProxy) app.UseForwardedHeaders();
app.UseExceptionHandler(_ => { });
app.UseStatusCodePages(StatusCodeBodies.WriteAsync);
if (corsOrigins.Length > 0) app.UseCors();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.MapHealthChecks("/health", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") });

var api = app.MapGroup("/api/v1");
api.MapGet("/info", () => new InfoDto("relational", "v1")).WithTags("Serwis");
api.MapBaseResources();
api.MapLeagueDetails();
api.MapHistories();
api.MapMatches();

app.Run();

public sealed record InfoDto(string Database, string ApiVersion);

public partial class Program;
