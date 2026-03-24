using GrandPrixTycoon.App.Infrastructure;
using GrandPrixTycoon.Application.Championship;
using GrandPrixTycoon.Application.Countries;
using GrandPrixTycoon.Application.Drivers;
using GrandPrixTycoon.Application.Entries;
using GrandPrixTycoon.Application.Finance;
using GrandPrixTycoon.Application.Game;
using GrandPrixTycoon.Application.Game.Finance;
using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;
using GrandPrixTycoon.Application.Game.RaceWeekend.Weather;
using GrandPrixTycoon.Application.Game.Rules;
using GrandPrixTycoon.Application.Game.Contracts;
using GrandPrixTycoon.Application.Game.Drivers;
using GrandPrixTycoon.Application.Game.Inbox;
using GrandPrixTycoon.Application.Game.Negotiations;
using GrandPrixTycoon.Application.Game.Roster;
using GrandPrixTycoon.Application.Game.Staff;
using GrandPrixTycoon.Application.Inbox;
using GrandPrixTycoon.Application.Negotiations;
using GrandPrixTycoon.Application.Personnel;
using GrandPrixTycoon.Application.Contracts;
using GrandPrixTycoon.Application.Races;
using GrandPrixTycoon.Application.Results;
using GrandPrixTycoon.Application.Seasons;
using GrandPrixTycoon.Application.Series;
using GrandPrixTycoon.Application.Teams;
using GrandPrixTycoon.Application.Tracks;
using GrandPrixTycoon.Application.Tracks.Layouts;
using GrandPrixTycoon.Infrastructure.Championship;
using GrandPrixTycoon.Infrastructure.Contracts;
using GrandPrixTycoon.Infrastructure.Countries;
using GrandPrixTycoon.Infrastructure.Drivers;
using GrandPrixTycoon.Infrastructure.Entries;
using GrandPrixTycoon.Infrastructure.Finance;
using GrandPrixTycoon.Infrastructure.Game;
using GrandPrixTycoon.Infrastructure.Inbox;
using GrandPrixTycoon.Infrastructure.Negotiations;
using GrandPrixTycoon.Infrastructure.Personnel;
using GrandPrixTycoon.Infrastructure.RaceWeekend;
using GrandPrixTycoon.Infrastructure.Races;
using GrandPrixTycoon.Infrastructure.Results;
using GrandPrixTycoon.Infrastructure.Seasons;
using GrandPrixTycoon.Infrastructure.Series;
using GrandPrixTycoon.Infrastructure.Teams;
using GrandPrixTycoon.Application.Game.Car;
using GrandPrixTycoon.Infrastructure.Car;
using GrandPrixTycoon.Infrastructure.Staff;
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

            // Per-game SQLite database (replaces JSON contract persistence)
            builder.Services.AddSingleton(_ => new SqliteGameStateDatabase(FileSystem.AppDataDirectory));
            builder.Services.AddSingleton<IContractRepository, SqliteContractRepository>();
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

            builder.Services.AddSingleton<ISimulatedCalendarGenerator, SimulatedCalendarGenerator>();

            builder.Services.AddSingleton<ISeasonCalendarProvider>(sp =>
                new CalendarResolver(
                    sp.GetRequiredService<ISeasonCatalog>(),
                    sp.GetRequiredService<ISeasonDetailsService>(),
                    sp.GetRequiredService<ISimulatedCalendarGenerator>()));

            // Finance
            builder.Services.AddSingleton<IFinanceRepository>(sp =>
                new SqliteFinanceRepository(sp.GetRequiredService<SqliteGameStateDatabase>()));

            builder.Services.AddSingleton<IFinanceService>(sp => new FinanceService(
                sp.GetRequiredService<IFinanceRepository>(),
                sp.GetRequiredService<IGameSessionService>(),
                sp.GetRequiredService<ISeriesSlugResolver>(),
                sp.GetRequiredService<ICarRepository>()));

            builder.Services.AddSingleton<TimeCheckpointPlanner>();

            builder.Services.AddSingleton<IFinanceSeedService>(sp => new FinanceSeedService(
                sp.GetRequiredService<IFinanceRepository>(),
                sp.GetRequiredService<ISeasonEntryCatalog>(),
                sp.GetRequiredService<IContractRepository>(),
                sp.GetRequiredService<ISeriesSlugResolver>()));
            builder.Services.AddSingleton<ITimeProgressionWorkflowRepository>(sp =>
                new SqliteTimeProgressionWorkflowRepository(sp.GetRequiredService<SqliteGameStateDatabase>()));

            builder.Services.AddSingleton<ITimeProgressionService>(sp =>
                new TimeProgressionService(
                    sp.GetRequiredService<IGameSessionService>(),
                    sp.GetRequiredService<IChampionshipService>(),
                    sp.GetRequiredService<ISeasonCalendarProvider>(),
                    sp.GetRequiredService<ISeasonCatalog>(),
                    sp.GetRequiredService<IFinanceService>(),
                    sp.GetRequiredService<ICarDevelopmentService>(),
                    sp.GetRequiredService<Application.Game.IContractTimeProcessor>(),
                    sp.GetRequiredService<ISeasonTransitionService>(),
                    sp.GetRequiredService<IContractRepository>(),
                    sp.GetRequiredService<ICarRepository>(),
                    sp.GetRequiredService<IInboxService>(),
                    sp.GetRequiredService<TimeCheckpointPlanner>(),
                    sp.GetRequiredService<ITimeProgressionWorkflowRepository>()));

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

            builder.Services.AddSingleton<ICurrentGameSession, CurrentGameSession>();

            builder.Services.AddSingleton<IChampionshipRepository>(sp =>
                new SqliteChampionshipRepository(sp.GetRequiredService<SqliteGameStateDatabase>()));

            builder.Services.AddSingleton<IChampionshipService>(sp => new ChampionshipService(
                sp.GetRequiredService<IChampionshipRepository>(),
                sp.GetRequiredService<IGameSessionService>(),
                sp.GetRequiredService<ISeasonDetailsService>(),
                sp.GetRequiredService<ISeasonCalendarProvider>()));

            // Championship Rules Engine
            builder.Services.AddSingleton<ISeriesSlugResolver>(sp =>
                new SeriesSlugResolver(sp.GetRequiredService<ISeriesCatalog>()));
            builder.Services.AddSingleton<IChampionshipRulesValidator, ChampionshipRulesValidator>();

            builder.Services.AddSingleton<IChampionshipRulesResolver>(sp =>
                new ChampionshipRulesResolver(
                    sp.GetRequiredService<ISeriesSlugResolver>(),
                    sp.GetRequiredService<IChampionshipRulesValidator>()));

            builder.Services.AddSingleton<IResultScorer, ResultScorer>();
            builder.Services.AddSingleton<IWeekendResultOfficializer>(sp =>
                new WeekendResultOfficializer(
                    sp.GetRequiredService<IResultScorer>(),
                    sp.GetRequiredService<IChampionshipRulesValidator>()));

            // Track layout loading: authored layouts → archetype fallback
            builder.Services.AddSingleton<ITrackLayoutSerializer, TrackLayoutSerializer>();
            builder.Services.AddSingleton<ITrackLayoutDemandProfileBuilder, TrackLayoutDemandProfileBuilder>();
            builder.Services.AddSingleton<IAuthoredTrackLayoutProvider>(sp =>
                new MauiAuthoredTrackLayoutProvider(
                    new[]
                    {
                        "data/tracks/layouts/14-default-layout.json",
                        "data/tracks/layouts/1043-default-layout.json"
                    },
                    sp.GetRequiredService<ITrackLayoutSerializer>()));
            builder.Services.AddSingleton<TrackDemandProfileProvider>();
            builder.Services.AddSingleton<ITrackDemandProfileProvider>(sp =>
                new AuthoredTrackDemandProfileProvider(
                    sp.GetRequiredService<IAuthoredTrackLayoutProvider>(),
                    sp.GetRequiredService<ITrackLayoutDemandProfileBuilder>(),
                    sp.GetRequiredService<TrackDemandProfileProvider>()));
            builder.Services.AddSingleton<ISeriesSimulationProfileValidator, SeriesSimulationProfileValidator>();
            builder.Services.AddSingleton<ISeriesSimulationProfileProvider, SeriesSimulationProfileProvider>();
            builder.Services.AddSingleton(_ =>
                MauiStep8DriverModelTuningLoader.Load("data/simulation/step8-driver-model-tuning.json"));
            builder.Services.AddSingleton<IDriverPerformanceProfileFactory>(sp =>
                new DriverPerformanceProfileFactory(sp.GetRequiredService<Step8DriverModelTuning>()));
            builder.Services.AddSingleton<IDriverStep8StateRepository>(sp =>
                new SqliteDriverStep8StateRepository(sp.GetRequiredService<SqliteGameStateDatabase>()));
            builder.Services.AddSingleton<SessionWeatherTrackStateProjector>();
            builder.Services.AddSingleton<IWeekendWeatherTruthResolver, DeterministicWeekendWeatherTruthResolver>();
            builder.Services.AddSingleton<ISharedDriverDerivationStage>(sp => new DeterministicSharedDriverDerivationStage(sp.GetRequiredService<Step8DriverModelTuning>()));
            builder.Services.AddSingleton<IMentalRuntimeInfluenceStage>(sp => new DeterministicMentalRuntimeInfluenceStage(sp.GetRequiredService<Step8DriverModelTuning>()));
            builder.Services.AddSingleton<IWetWeatherResolutionStage>(sp => new DeterministicWetWeatherResolutionStage(sp.GetRequiredService<Step8DriverModelTuning>()));
            builder.Services.AddSingleton<ITireInputAssemblyStage>(sp => new DeterministicTireInputAssemblyStage(sp.GetRequiredService<Step8DriverModelTuning>()));
            builder.Services.AddSingleton<ITireModelStage, DeterministicTireModelStage>();
            builder.Services.AddSingleton<IBaselineDriverPerformanceStage>(sp => new DeterministicBaselineDriverPerformanceStage(sp.GetRequiredService<Step8DriverModelTuning>()));
            builder.Services.AddSingleton<IRacecraftTriggerStage>(sp => new DeterministicRacecraftTriggerStage(sp.GetRequiredService<Step8DriverModelTuning>()));
            builder.Services.AddSingleton<IRacecraftResolutionStage>(sp => new DeterministicRacecraftResolutionStage(sp.GetRequiredService<Step8DriverModelTuning>()));
            builder.Services.AddSingleton<IImmediateDriverConsequenceStage>(sp => new DeterministicImmediateDriverConsequenceStage(sp.GetRequiredService<Step8DriverModelTuning>()));
            builder.Services.AddSingleton<IMentalTransitionStage>(sp => new DeterministicMentalTransitionStage(sp.GetRequiredService<Step8DriverModelTuning>()));
            builder.Services.AddSingleton<IDriverSimulationPipeline>(sp => new DriverSimulationPipeline(
                sp.GetRequiredService<ISharedDriverDerivationStage>(),
                sp.GetRequiredService<IMentalRuntimeInfluenceStage>(),
                sp.GetRequiredService<IWetWeatherResolutionStage>(),
                sp.GetRequiredService<ITireInputAssemblyStage>(),
                sp.GetRequiredService<ITireModelStage>(),
                sp.GetRequiredService<IBaselineDriverPerformanceStage>(),
                sp.GetRequiredService<IRacecraftTriggerStage>(),
                sp.GetRequiredService<IRacecraftResolutionStage>(),
                sp.GetRequiredService<IImmediateDriverConsequenceStage>(),
                sp.GetRequiredService<IMentalTransitionStage>()));
            builder.Services.AddSingleton<IRaceWeekendSimulationContextFactory, RaceWeekendSimulationContextFactory>();
            builder.Services.AddSingleton<Step8BridgeArtifactStore>();
            builder.Services.AddSingleton<RaceWeekendSimulationBridge>(sp =>
                new RaceWeekendSimulationBridge(
                    sp.GetRequiredService<IDriverSimulationPipeline>(),
                    sp.GetRequiredService<SessionWeatherTrackStateProjector>(),
                    sp.GetRequiredService<Step8DriverModelTuning>()));
            builder.Services.AddSingleton<IRaceWeekendSimulationBridge>(sp => sp.GetRequiredService<RaceWeekendSimulationBridge>());
            builder.Services.AddSingleton<DriverWeekendObservabilityService>(sp =>
                new DriverWeekendObservabilityService(
                    sp.GetRequiredService<Step8BridgeArtifactStore>(),
                    sp.GetRequiredService<Step8DriverModelTuning>()));
            builder.Services.AddSingleton<DriverInsightRuntimeStore>();
            builder.Services.AddSingleton<IDriverInsightService>(sp => new DriverInsightService(
                sp.GetRequiredService<DriverInsightRuntimeStore>(),
                sp.GetRequiredService<IGameSessionService>(),
                sp.GetRequiredService<IInboxService>(),
                sp.GetRequiredService<IDriverStep8StateRepository>()));
            builder.Services.AddSingleton<IRaceWeekendResolver>(sp => new AdvancedRaceWeekendResolver(
                sp.GetRequiredService<RaceWeekendSimulationBridge>(),
                sp.GetRequiredService<Step8BridgeArtifactStore>()));
            builder.Services.AddSingleton<IRaceWeekendCompletionRepository>(sp =>
                new SqliteRaceWeekendCompletionRepository(sp.GetRequiredService<SqliteGameStateDatabase>()));
            builder.Services.AddSingleton<IRaceWeekendService>(sp => new RaceWeekendService(
                sp.GetRequiredService<IDriverStep8StateRepository>(),
                sp.GetRequiredService<IGameSessionService>(),
                sp.GetRequiredService<ISeasonCalendarProvider>(),
                sp.GetRequiredService<ISeasonDetailsService>(),
                sp.GetRequiredService<IRaceWeekendSimulationContextFactory>(),
                sp.GetRequiredService<IRaceWeekendResolver>(),
                sp.GetRequiredService<IChampionshipService>(),
                sp.GetRequiredService<IChampionshipRulesResolver>(),
                sp.GetRequiredService<IWeekendResultOfficializer>(),
                sp.GetRequiredService<ISeasonCatalog>(),
                sp.GetRequiredService<IFinanceService>(),
                sp.GetRequiredService<ITimeProgressionService>(),
                sp.GetRequiredService<IRaceWeekendCompletionRepository>(),
                sp.GetRequiredService<DriverWeekendObservabilityService>(),
                sp.GetRequiredService<IDriverInsightService>(),
                sp.GetRequiredService<Step8BridgeArtifactStore>()));

            builder.Services.AddSingleton<IDashboardService>(sp => new DashboardService(
                sp.GetRequiredService<IGameSessionService>(),
                sp.GetRequiredService<ISeasonCatalog>(),
                sp.GetRequiredService<ISeasonEntryCatalog>(),
                sp.GetRequiredService<IDriverAssignmentCatalog>(),
                sp.GetRequiredService<IContractManagementService>(),
                sp.GetRequiredService<ISeasonCalendarProvider>(),
                sp.GetRequiredService<IChampionshipService>(),
                sp.GetRequiredService<IFinanceService>(),
                sp.GetRequiredService<ICarDevelopmentService>()));
            builder.Services.AddSingleton<IGameSessionBootstrapService>(sp => new GameSessionBootstrapService(
                sp.GetRequiredService<IGameSessionService>(),
                sp.GetRequiredService<IContractSeedService>(),
                sp.GetRequiredService<IFinanceSeedService>(),
                sp.GetRequiredService<IStaffSeedService>(),
                sp.GetRequiredService<ICarSeedService>()));

            builder.Services.AddSingleton<IRosterService>(sp => new RosterService(
                sp.GetRequiredService<IGameSessionService>(),
                sp.GetRequiredService<IContractRepository>()));

            builder.Services.AddSingleton<IContractManagementService>(sp => new ContractManagementService(
                sp.GetRequiredService<IGameSessionService>(),
                sp.GetRequiredService<IContractRepository>(),
                sp.GetRequiredService<IFinanceService>()));

            builder.Services.AddSingleton<Application.Game.IContractTimeProcessor>(sp => new ContractTimeProcessor(
                sp.GetRequiredService<IGameSessionService>(),
                sp.GetRequiredService<IContractRepository>(),
                sp.GetRequiredService<IStaffRepository>(),
                sp.GetRequiredService<IFinanceService>(),
                sp.GetRequiredService<IInboxService>()));

            builder.Services.AddSingleton<ISeasonTransitionService>(sp => new SeasonTransitionService(
                sp.GetRequiredService<IGameSessionService>(),
                sp.GetRequiredService<IInboxService>(),
                sp.GetRequiredService<IChampionshipService>()));

            builder.Services.AddSingleton<IContractSeedService>(sp => new ContractSeedService(
                sp.GetRequiredService<IContractRepository>(),
                sp.GetRequiredService<ISeasonEntryCatalog>(),
                sp.GetRequiredService<IDriverAssignmentCatalog>()));

            builder.Services.AddSingleton<IInboxRepository, SqliteInboxRepository>();
            builder.Services.AddSingleton<IInboxService>(sp => new InboxService(
                sp.GetRequiredService<IInboxRepository>(),
                sp.GetRequiredService<IGameSessionService>()));

            builder.Services.AddSingleton<INegotiationRepository, SqliteNegotiationRepository>();
            builder.Services.AddSingleton<INegotiationService>(sp => new NegotiationService(
                sp.GetRequiredService<INegotiationRepository>(),
                sp.GetRequiredService<IContractRepository>(),
                sp.GetRequiredService<IContractManagementService>(),
                sp.GetRequiredService<IFinanceService>(),
                sp.GetRequiredService<IInboxService>(),
                sp.GetRequiredService<IGameSessionService>()));

            // Staff
            builder.Services.AddSingleton<IStaffRepository>(sp =>
                new SqliteStaffRepository(sp.GetRequiredService<SqliteGameStateDatabase>()));

            builder.Services.AddSingleton<IStaffSeedService>(sp => new StaffSeedService(
                sp.GetRequiredService<IStaffRepository>(),
                sp.GetRequiredService<IContractRepository>(),
                sp.GetRequiredService<IFinanceRepository>(),
                sp.GetRequiredService<ISeasonEntryCatalog>(),
                sp.GetRequiredService<ISeriesSlugResolver>()));

            builder.Services.AddSingleton<IStaffService>(sp => new StaffService(
                sp.GetRequiredService<IStaffRepository>(),
                sp.GetRequiredService<IContractRepository>(),
                sp.GetRequiredService<IFinanceRepository>(),
                sp.GetRequiredService<IGameSessionService>(),
                sp.GetRequiredService<ISeriesSlugResolver>(),
                sp.GetRequiredService<IFinanceService>()));

            builder.Services.AddSingleton<ITechnicalDepartmentEvaluator, TechnicalDepartmentEvaluator>();
            builder.Services.AddSingleton<ISeriesDevelopmentProfileValidator, SeriesDevelopmentProfileValidator>();

            // Car & Development
            builder.Services.AddSingleton<ICarRepository>(sp =>
                new SqliteCarRepository(sp.GetRequiredService<SqliteGameStateDatabase>()));

            builder.Services.AddSingleton<ICarSeedService>(sp => new CarSeedService(
                sp.GetRequiredService<ICarRepository>(),
                sp.GetRequiredService<ISeasonEntryCatalog>(),
                sp.GetRequiredService<ISeriesSlugResolver>()));

            builder.Services.AddSingleton<ICarDevelopmentService>(sp => new CarDevelopmentService(
                sp.GetRequiredService<ICarRepository>(),
                sp.GetRequiredService<IStaffRepository>(),
                sp.GetRequiredService<IGameSessionService>(),
                sp.GetRequiredService<IFinanceService>(),
                sp.GetRequiredService<ISeriesSlugResolver>(),
                sp.GetRequiredService<ITechnicalDepartmentEvaluator>(),
                sp.GetRequiredService<ISeriesDevelopmentProfileValidator>()));

            return builder.Build();
        }
    }
}
