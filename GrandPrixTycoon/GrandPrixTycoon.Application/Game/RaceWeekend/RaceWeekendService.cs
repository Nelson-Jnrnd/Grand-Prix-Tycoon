using GrandPrixTycoon.Application.Championship;
using GrandPrixTycoon.Application.Game;
using GrandPrixTycoon.Application.Game.Drivers;
using GrandPrixTycoon.Application.Game.Finance;
using GrandPrixTycoon.Application.Game.Rules;
using GrandPrixTycoon.Application.Seasons;
using System.Text.Json;
using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.Game;
using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

/// <summary>
/// Orchestrates the race weekend pipeline by coordinating context loading,
/// result resolution, rules-based scoring, championship application, and session state updates.
/// </summary>
public sealed class RaceWeekendService : IRaceWeekendService
{
    private readonly IDriverStep8StateRepository _driverStep8StateRepository;
    private readonly IGameSessionService _sessionService;
    private readonly ISeasonCalendarProvider _calendarProvider;
    private readonly ISeasonDetailsService _seasonDetailsService;
    private readonly IRaceWeekendSimulationContextFactory _simulationContextFactory;
    private readonly IRaceWeekendResolver _resolver;
    private readonly IChampionshipService _championshipService;
    private readonly IChampionshipRulesResolver _rulesResolver;
    private readonly IWeekendResultOfficializer _officializer;
    private readonly ISeasonCatalog _seasonCatalog;
    private readonly IFinanceService _financeService;
    private readonly ITimeProgressionService _timeProgressionService;
    private readonly IRaceWeekendCompletionRepository _completionRepository;
    private readonly DriverWeekendObservabilityService _driverObservabilityService;
    private readonly IDriverInsightService _driverInsightService;
    private readonly Step8BridgeArtifactStore _bridgeArtifactStore;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public RaceWeekendService(
        IDriverStep8StateRepository driverStep8StateRepository,
        IGameSessionService sessionService,
        ISeasonCalendarProvider calendarProvider,
        ISeasonDetailsService seasonDetailsService,
        IRaceWeekendSimulationContextFactory simulationContextFactory,
        IRaceWeekendResolver resolver,
        IChampionshipService championshipService,
        IChampionshipRulesResolver rulesResolver,
        IWeekendResultOfficializer officializer,
        ISeasonCatalog seasonCatalog,
        IFinanceService financeService,
        ITimeProgressionService timeProgressionService,
        IRaceWeekendCompletionRepository completionRepository,
        DriverWeekendObservabilityService driverObservabilityService,
        IDriverInsightService driverInsightService,
        Step8BridgeArtifactStore bridgeArtifactStore)
    {
        _driverStep8StateRepository = driverStep8StateRepository ?? throw new ArgumentNullException(nameof(driverStep8StateRepository));
        _sessionService = sessionService ?? throw new ArgumentNullException(nameof(sessionService));
        _calendarProvider = calendarProvider ?? throw new ArgumentNullException(nameof(calendarProvider));
        _seasonDetailsService = seasonDetailsService ?? throw new ArgumentNullException(nameof(seasonDetailsService));
        _simulationContextFactory = simulationContextFactory ?? throw new ArgumentNullException(nameof(simulationContextFactory));
        _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
        _championshipService = championshipService ?? throw new ArgumentNullException(nameof(championshipService));
        _rulesResolver = rulesResolver ?? throw new ArgumentNullException(nameof(rulesResolver));
        _officializer = officializer ?? throw new ArgumentNullException(nameof(officializer));
        _seasonCatalog = seasonCatalog ?? throw new ArgumentNullException(nameof(seasonCatalog));
        _financeService = financeService ?? throw new ArgumentNullException(nameof(financeService));
        _timeProgressionService = timeProgressionService ?? throw new ArgumentNullException(nameof(timeProgressionService));
        _completionRepository = completionRepository ?? throw new ArgumentNullException(nameof(completionRepository));
        _driverObservabilityService = driverObservabilityService ?? throw new ArgumentNullException(nameof(driverObservabilityService));
        _driverInsightService = driverInsightService ?? throw new ArgumentNullException(nameof(driverInsightService));
        _bridgeArtifactStore = bridgeArtifactStore ?? throw new ArgumentNullException(nameof(bridgeArtifactStore));
    }

    public async Task<RaceWeekendContext> GetContextAsync(Guid gameId, int round, CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        if (session.Status == GameStatus.Failed)
            throw new InvalidOperationException("The team can no longer continue the season because finances have failed.");

        var championship = await _championshipService.GetSnapshotAsync(gameId, ct).ConfigureAwait(false);
        if (championship.IsSeasonComplete)
            throw new InvalidOperationException("All rounds for the active season already have official results.");

        var expectedRound = championship.NextRound ?? (championship.CurrentRound + 1);
        if (round != expectedRound)
            throw new InvalidOperationException(
                $"Requested round {round} but the next expected round is {expectedRound}.");

        var calendarItem = await FindCalendarItemAsync(session.CurrentSeasonId, round, ct);
        var entries = await _seasonDetailsService.GetEntriesAsync(session.CurrentSeasonId, ct);

        return new RaceWeekendContext(
            session.SeriesId,
            calendarItem.Round,
            calendarItem.RaceId,
            calendarItem.TrackId,
            calendarItem.RaceName,
            calendarItem.TrackName,
            calendarItem.Country,
            calendarItem.Locality,
            calendarItem.Date ?? session.CurrentDate,
            entries);
    }

    /// <summary>
    /// Resolves qualifying and race positions, then applies championship scoring rules.
    /// Returns a fully scored result ready for display and finalization.
    /// </summary>
    public async Task<OfficialWeekendResult> SimulateAsync(Guid gameId, int round, CancellationToken ct = default)
    {
        var context = await GetContextAsync(gameId, round, ct);
        var simulationContext = await _simulationContextFactory
            .CreateAsync(gameId, context, ct)
            .ConfigureAwait(false);
        var rawResult = _resolver.Resolve(simulationContext);

        // Apply championship scoring rules so the returned result is display-ready
        var session = await _sessionService.GetByIdAsync(gameId, ct)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        if (session.Status == GameStatus.Failed)
            throw new InvalidOperationException("The team can no longer continue the season because finances have failed.");

        var season = await _seasonCatalog.FindByIdAsync(session.CurrentSeasonId, ct);
        var seasonYear = season?.Year ?? 0;

        var rules = await _rulesResolver.ResolveAsync(session.SeriesId, seasonYear, round, ct);
        if (rules is null)
            throw new InvalidOperationException($"No rules profile is configured for series {session.SeriesId}, year {seasonYear}, round {round}.");

        return _officializer.Officialize(rawResult, rules, session.CurrentSeasonId, nameof(RaceWeekendService));
    }

    /// <summary>
    /// Commits a scored result to the championship state, advances the session date,
    /// and marks the round complete. The result must have been produced by <see cref="SimulateAsync"/>.
    /// </summary>
    public async Task<WeekendCompletionResult> FinalizeAsync(Guid gameId, OfficialWeekendResult result, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(result);

        var session = await _sessionService.GetByIdAsync(gameId, ct)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        if (session.Status == GameStatus.Failed)
            throw new InvalidOperationException("The team can no longer continue the season because finances have failed.");

        var calendarItem = await FindCalendarItemAsync(session.CurrentSeasonId, result.Round, ct);
        var raceDate = calendarItem.Date ?? session.CurrentDate;
        var state = await _completionRepository.GetAsync(gameId, result.Round, ct).ConfigureAwait(false)
            ?? new RaceWeekendCompletionState(
                result.Round,
                result.RaceId,
                result.RaceName,
                RaceWeekendCompletionStage.None,
                RaceWeekendFailureStage.None,
                null,
                null,
                null,
                null,
                null,
                DateTimeOffset.UtcNow);
        var resumeFromStage = state.Stage;

        if (state.Stage == RaceWeekendCompletionStage.Failed &&
            state.FailureStage == RaceWeekendFailureStage.Progression)
        {
            throw new InvalidOperationException(
                "Weekend progression previously failed after championship/finance stages. Manual recovery is required before retrying finalize.");
        }

        state = state with
        {
            RaceId = result.RaceId,
            RaceName = result.RaceName,
            Stage = state.Stage < RaceWeekendCompletionStage.Officialized ? RaceWeekendCompletionStage.Officialized : state.Stage,
            FailureStage = RaceWeekendFailureStage.None,
            FailureMessage = null,
            OfficialWeekendJson = state.OfficialWeekendJson ?? JsonSerializer.Serialize(result, JsonOptions),
            UpdatedAt = DateTimeOffset.UtcNow
        };
        await _completionRepository.UpsertAsync(gameId, state, ct).ConfigureAwait(false);

        ChampionshipApplyResult applyResult;
        if (state.Stage < RaceWeekendCompletionStage.ChampionshipApplied)
        {
            applyResult = await _championshipService
                .ApplyOfficialRoundResultAsync(gameId, result.ChampionshipResult, ct)
                .ConfigureAwait(false);

            state = state with
            {
                Stage = RaceWeekendCompletionStage.ChampionshipApplied,
                ChampionshipApplyJson = JsonSerializer.Serialize(applyResult, JsonOptions),
                UpdatedAt = DateTimeOffset.UtcNow
            };
            await _completionRepository.UpsertAsync(gameId, state, ct).ConfigureAwait(false);
        }
        else
        {
            applyResult = DeserializeRequired<ChampionshipApplyResult>(
                state.ChampionshipApplyJson,
                "Stored championship apply result is missing for an already-applied weekend.");
        }

        RaceWeekendFinanceEffect financeEffect;
        if (state.Stage < RaceWeekendCompletionStage.FinanceApplied)
        {
            try
            {
                financeEffect = await _financeService
                    .ProcessRaceWeekendAsync(
                        gameId,
                        new RaceWeekendFinanceRequest(result.Round, result.RaceId, result.RaceName, raceDate),
                        ct)
                    .ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                state = state with
                {
                    Stage = RaceWeekendCompletionStage.Failed,
                    FailureStage = RaceWeekendFailureStage.Finance,
                    FailureMessage = ex.Message,
                    UpdatedAt = DateTimeOffset.UtcNow
                };
                await _completionRepository.UpsertAsync(gameId, state, ct).ConfigureAwait(false);
                throw;
            }

            state = state with
            {
                Stage = RaceWeekendCompletionStage.FinanceApplied,
                FinanceEffectJson = JsonSerializer.Serialize(financeEffect, JsonOptions),
                FailureStage = RaceWeekendFailureStage.None,
                FailureMessage = null,
                UpdatedAt = DateTimeOffset.UtcNow
            };
            await _completionRepository.UpsertAsync(gameId, state, ct).ConfigureAwait(false);
        }
        else
        {
            financeEffect = DeserializeRequired<RaceWeekendFinanceEffect>(
                state.FinanceEffectJson,
                "Stored finance effect is missing for an already-applied weekend.");
        }

        AdvanceResult postRaceAdvance;
        if (state.Stage < RaceWeekendCompletionStage.Completed)
        {
            state = state with
            {
                Stage = RaceWeekendCompletionStage.ProgressionStarted,
                UpdatedAt = DateTimeOffset.UtcNow
            };
            await _completionRepository.UpsertAsync(gameId, state, ct).ConfigureAwait(false);

            try
            {
                postRaceAdvance = await _timeProgressionService
                    .AdvanceAfterRaceWeekendAsync(gameId, result.Round, raceDate, ct)
                    .ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                state = state with
                {
                    Stage = RaceWeekendCompletionStage.Failed,
                    FailureStage = RaceWeekendFailureStage.Progression,
                    FailureMessage = ex.Message,
                    UpdatedAt = DateTimeOffset.UtcNow
                };
                await _completionRepository.UpsertAsync(gameId, state, ct).ConfigureAwait(false);
                throw;
            }

            state = state with
            {
                Stage = RaceWeekendCompletionStage.Completed,
                PostRaceAdvanceJson = JsonSerializer.Serialize(postRaceAdvance, JsonOptions),
                FailureStage = RaceWeekendFailureStage.None,
                FailureMessage = null,
                UpdatedAt = DateTimeOffset.UtcNow
            };
            await _completionRepository.UpsertAsync(gameId, state, ct).ConfigureAwait(false);
        }
        else
        {
            postRaceAdvance = DeserializeRequired<AdvanceResult>(
                state.PostRaceAdvanceJson,
                "Stored post-race advance result is missing for a completed weekend.");
        }

        var snapshot = await _championshipService.GetSnapshotAsync(gameId, ct).ConfigureAwait(false);
        var driverDebrief = _driverObservabilityService.BuildWeekendDebrief(
            gameId,
            result,
            raceDate,
            calendarItem.TrackId,
            session.TeamId);
        driverDebrief = await _driverInsightService
            .PublishWeekendInsightsAsync(gameId, session.TeamId, driverDebrief, ct)
            .ConfigureAwait(false);
        await PersistDriverDynamicStateAsync(gameId, result.Round, ct).ConfigureAwait(false);
        _bridgeArtifactStore.Clear(gameId, result.Round);

        return new WeekendCompletionResult(
            result,
            applyResult,
            snapshot,
            financeEffect,
            postRaceAdvance,
            driverDebrief,
            WasRecovered: resumeFromStage >= RaceWeekendCompletionStage.ChampionshipApplied);
    }

    private static T DeserializeRequired<T>(string? json, string errorMessage)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new InvalidOperationException(errorMessage);

        return JsonSerializer.Deserialize<T>(json, JsonOptions)
            ?? throw new InvalidOperationException(errorMessage);
    }

    private async Task PersistDriverDynamicStateAsync(Guid gameId, int round, CancellationToken ct)
    {
        if (!_bridgeArtifactStore.TryGet(gameId, round, out var artifact) || artifact is null)
        {
            return;
        }

        var snapshots = artifact.PublicResult.Entrants
            .Where(profile => profile.Entrant.DriverPageId.HasValue)
            .Select(profile => new PersistedDriverDynamicStateSnapshot(
                profile.Entrant.DriverPageId!.Value,
                profile.Entrant.DriverFoundation.Driver.DynamicState,
                DriverStep8PersistenceSchemaVersions.DynamicState,
                DateTimeOffset.UtcNow))
            .ToList();

        await _driverStep8StateRepository
            .UpsertDynamicStatesAsync(gameId, snapshots, ct)
            .ConfigureAwait(false);
    }

    private async Task<CalendarItem> FindCalendarItemAsync(int seasonId, int round, CancellationToken ct)
    {
        var calendar = await _calendarProvider.GetDatedCalendarAsync(seasonId, ct);
        return calendar.FirstOrDefault(c => c.Round == round)
            ?? throw new InvalidOperationException($"No calendar item found for round {round}.");
    }
}
