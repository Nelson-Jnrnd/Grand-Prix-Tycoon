using GrandPrixTycoon.App.Infrastructure;
using GrandPrixTycoon.Application.Countries;
using GrandPrixTycoon.Application.Drivers;
using GrandPrixTycoon.Application.Entries;
using GrandPrixTycoon.Application.Game;
using GrandPrixTycoon.Application.Personnel;
using GrandPrixTycoon.Application.Contracts;
using GrandPrixTycoon.Application.Races;
using GrandPrixTycoon.Application.Results;
using GrandPrixTycoon.Application.Seasons;
using GrandPrixTycoon.Application.Series;
using GrandPrixTycoon.Application.Teams;
using GrandPrixTycoon.Application.Tracks;
using GrandPrixTycoon.Infrastructure.Contracts;
using GrandPrixTycoon.Infrastructure.Countries;
using GrandPrixTycoon.Infrastructure.Drivers;
using GrandPrixTycoon.Infrastructure.Entries;
using GrandPrixTycoon.Infrastructure.Game;
using GrandPrixTycoon.Infrastructure.Personnel;
using GrandPrixTycoon.Infrastructure.Races;
using GrandPrixTycoon.Infrastructure.Results;
using GrandPrixTycoon.Infrastructure.Seasons;
using GrandPrixTycoon.Infrastructure.Series;
using GrandPrixTycoon.Infrastructure.Teams;
using GrandPrixTycoon.Infrastructure.Tracks;
using Microsoft.Extensions.Logging;
using MudBlazor.Services;

namespace GrandPrixTycoon.App
{
    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp()
        {
            var builder = MauiApp.CreateBuilder();
            builder
                .UseMauiApp<App>()
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                });

            builder.Services.AddMauiBlazorWebView();
            builder.Services.AddMudServices();

#if DEBUG
            builder.Services.AddBlazorWebViewDeveloperTools();
    		builder.Logging.AddDebug();
#endif

            builder.Services.AddSingleton<ICountryJsonSource>(_ =>
                new MauiRawCountryJsonSource("data/countries.json"));

            builder.Services.AddSingleton<ICountryCatalog, JsonCountryCatalog>();

            var contractPath = Path.Combine(FileSystem.AppDataDirectory, "contracts.json");
            builder.Services.AddSingleton<IContractStore>(_ => new FileContractStore(contractPath, ContractSeedData.CreateJson));
            builder.Services.AddSingleton<IContractRepository, JsonContractRepository>();
            builder.Services.AddSingleton<ContractService>();

            var gameSessionPath = Path.Combine(FileSystem.AppDataDirectory, "game_sessions.json");
            builder.Services.AddSingleton<IGameSessionStore>(_ =>
                new FileGameSessionStore(gameSessionPath, GameSessionSeedData.CreateJson));
            builder.Services.AddSingleton<IGameSessionRepository, JsonGameSessionRepository>();
            builder.Services.AddSingleton<IGameSessionService>(sp => new GameSessionService(
                sp.GetRequiredService<IGameSessionRepository>(),
                sp.GetRequiredService<ISeriesCatalog>(),
                sp.GetRequiredService<ISeriesOverviewService>(),
                sp.GetRequiredService<ISeasonDetailsService>()));

            builder.Services.AddSingleton<IPersonnelJsonSource>(_ =>
                new MauiRawPersonnelJsonSource("data/personnel.json"));

            builder.Services.AddSingleton<IPersonnelCatalog, JsonPersonnelCatalog>();

            builder.Services.AddSingleton(_ =>
                new MauiDriverDatabaseSource("data/fia_drivers.sqlite"));

            builder.Services.AddSingleton<IDriverCatalog>(sp =>
            {
                var dbPath = sp.GetRequiredService<MauiDriverDatabaseSource>().DatabasePath;
                var countryCatalog = sp.GetRequiredService<ICountryCatalog>();
                return new SqliteDriverCatalog(dbPath, countryCatalog);
            });

            builder.Services.AddSingleton<ITeamCatalog>(sp =>
                new SqliteTeamCatalog(sp.GetRequiredService<MauiDriverDatabaseSource>().DatabasePath));

            builder.Services.AddSingleton<ITrackCatalog>(sp =>
                new SqliteTrackCatalog(sp.GetRequiredService<MauiDriverDatabaseSource>().DatabasePath));

            builder.Services.AddSingleton<ISeriesCatalog>(sp =>
                new SqliteSeriesCatalog(sp.GetRequiredService<MauiDriverDatabaseSource>().DatabasePath));

            builder.Services.AddSingleton<ISeriesOverviewService>(sp =>
                new SqliteSeriesOverviewService(sp.GetRequiredService<MauiDriverDatabaseSource>().DatabasePath));

            builder.Services.AddSingleton<ISeasonCatalog>(sp =>
                new SqliteSeasonCatalog(sp.GetRequiredService<MauiDriverDatabaseSource>().DatabasePath));

            builder.Services.AddSingleton<IRaceCatalog>(sp =>
                new SqliteRaceCatalog(sp.GetRequiredService<MauiDriverDatabaseSource>().DatabasePath));

            builder.Services.AddSingleton<IRaceResultCatalog>(sp =>
                new SqliteRaceResultCatalog(sp.GetRequiredService<MauiDriverDatabaseSource>().DatabasePath));

            builder.Services.AddSingleton<ISeasonEntryCatalog>(sp =>
                new SqliteSeasonEntryCatalog(sp.GetRequiredService<MauiDriverDatabaseSource>().DatabasePath));

            builder.Services.AddSingleton<IDriverAssignmentCatalog>(sp =>
                new SqliteDriverAssignmentCatalog(sp.GetRequiredService<MauiDriverDatabaseSource>().DatabasePath));

            builder.Services.AddSingleton<ISeasonDetailsService>(sp =>
                new SqliteSeasonDetailsService(sp.GetRequiredService<MauiDriverDatabaseSource>().DatabasePath));

            builder.Services.AddSingleton<IRaceDetailsService>(sp =>
                new SqliteRaceDetailsService(sp.GetRequiredService<MauiDriverDatabaseSource>().DatabasePath));

            builder.Services.AddSingleton<IDriverIndexService>(sp =>
                new SqliteDriverIndexService(sp.GetRequiredService<MauiDriverDatabaseSource>().DatabasePath));

            builder.Services.AddSingleton<IDriverProfileService>(sp =>
                new SqliteDriverProfileService(sp.GetRequiredService<MauiDriverDatabaseSource>().DatabasePath));

            builder.Services.AddSingleton<ITeamIndexService>(sp =>
                new SqliteTeamIndexService(sp.GetRequiredService<MauiDriverDatabaseSource>().DatabasePath));

            builder.Services.AddSingleton<ITeamProfileService>(sp =>
                new SqliteTeamProfileService(sp.GetRequiredService<MauiDriverDatabaseSource>().DatabasePath));

            return builder.Build();
        }
    }
}
