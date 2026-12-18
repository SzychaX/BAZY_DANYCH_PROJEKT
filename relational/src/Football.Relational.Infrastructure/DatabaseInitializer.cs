using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Football.Relational.Infrastructure;

/// <summary>Stosuje migracje i opcjonalnie ładuje dane przykładowe do pustej bazy.</summary>
public static class DatabaseInitializer
{
    public static async Task MigrateAsync(FootballDbContext db, bool seedDemoData, ILogger logger, CancellationToken ct = default)
    {
        await db.Database.MigrateAsync(ct);
        logger.LogInformation("Migracje bazy relacyjnej zastosowane");

        if (!seedDemoData) return;
        if (await db.Countries.AnyAsync(ct))
        {
            logger.LogInformation("Baza zawiera już dane, pomijam dane przykładowe");
            return;
        }

        await using var stream = typeof(DatabaseInitializer).Assembly
            .GetManifestResourceStream("Football.Relational.Infrastructure.Seed.demo-data.sql")
            ?? throw new InvalidOperationException("Brak osadzonego pliku demo-data.sql.");
        using var reader = new StreamReader(stream);
        var sql = await reader.ReadToEndAsync(ct);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync(sql, ct);
        await transaction.CommitAsync(ct);
        logger.LogInformation("Dane przykładowe załadowane");
    }
}
