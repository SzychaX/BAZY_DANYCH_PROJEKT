using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.DependencyInjection;

namespace Football.Relational.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddFootballDatabase(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<FootballDbContext>(options => Configure(options, connectionString));
        return services;
    }

    internal static void Configure(DbContextOptionsBuilder options, string connectionString) =>
        options
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention();
}

/// <summary>Używane tylko przez narzędzie dotnet-ef do generowania migracji (bez połączenia z bazą).</summary>
public sealed class DesignTimeFootballDbContextFactory : IDesignTimeDbContextFactory<FootballDbContext>
{
    public FootballDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<FootballDbContext>();
        DependencyInjection.Configure(options, "Host=localhost;Database=football_design");
        return new FootballDbContext(options.Options);
    }
}
