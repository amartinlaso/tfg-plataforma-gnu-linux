using Banking.Infrastructure.Configuration;
using Microsoft.Extensions.Options;
using Banking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;

namespace Banking.Api;

/// <summary>Agrupa la preparació de la base abans d’obrir HTTP.</summary>
public static class DatabaseInitializationExtensions
{
    /// <summary>Recrea opcionalment la base, crea l’esquema i prepara les dades inicials.</summary>
    public static async Task InitializeBankingDatabaseAsync(this WebApplication app)
    {
        var settings = app.Services.GetRequiredService<IOptions<BankingSettings>>().Value.Database;
        if (!settings.Enabled)
        {
            app.Logger.LogInformation("SQL Server is disabled; skipping database initialization");
            return;
        }
        var recreateDatabase = settings.RecreateOnStartup;
        await using var scope = app.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<BankingDbContext>();
        // Les ordres DDL poden trigar més; aquest context només s’utilitza durant l’arrencada.
        database.Database.SetCommandTimeout(60);
        try
        {
            app.Logger.LogInformation("Creating banking database schema before HTTP startup");

            if (recreateDatabase)
            {
                app.Logger.LogInformation("Recreating banking database: all existing data will be deleted");
                await database.Database.EnsureDeletedAsync();
            }

            await database.Database.EnsureCreatedAsync();

            await SeedData.InitializeAsync(database, settings.SeedProductCount);
            app.Logger.LogInformation("Banking database initialization completed");
        }
        catch (SqlException exception)
        {
            // SQL no disponible no impedeix consultar salut, versió i Scalar.
            // La inicialització no es reintenta; readiness comprova connexió i esquema.
            app.Logger.LogError(exception,
                "Banking database initialization failed; HTTP startup will continue. SQL-dependent operations may return 503");
        }
    }
}
