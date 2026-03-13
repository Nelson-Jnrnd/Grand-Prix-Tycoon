using GrandPrixTycoon.Application.Contracts;
using GrandPrixTycoon.Application.Championship;
using GrandPrixTycoon.Application.Game.Car;
using GrandPrixTycoon.Application.Game.Contracts;
using GrandPrixTycoon.Application.Game.Finance;
using GrandPrixTycoon.Application.Game.Inbox;
using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Application.Seasons;
using GrandPrixTycoon.Domain.Management.Car;
using GrandPrixTycoon.Domain.Management.Finance;
using GrandPrixTycoon.Domain.Game;
using GrandPrixTycoon.Domain.Racing;
using System.Text.Json;

namespace GrandPrixTycoon.Application.Game;

/// <summary>
/// Canonical date progression orchestrator for season checkpoints and date-driven side effects.
/// </summary>
public sealed class TimeProgressionService : ITimeProgressionService
{
    private readonly IGameSessionService _sessionService;
    private readonly IChampionshipService _championshipService;
    private readonly ISeasonCalendarProvider _calendarProvider;
    private readonly ISeasonCatalog _seasonCatalog;
    private readonly IFinanceTimeProcessor _financeProcessor;
    private readonly IDevelopmentTimeProcessor _developmentProcessor;
    private readonly Application.Game.IContractTimeProcessor _contractProcessor;
    private readonly ISeasonTransitionService _seasonTransitionService;
    private readonly IContractRepository _contractRepository;
    private readonly ICarRepository _carRepository;
    private readonly IInboxService _inboxService;
    private readonly TimeCheckpointPlanner _checkpointPlanner;
    private readonly ITimeProgressionWorkflowRepository _workflowRepository;
    private static readonly JsonSerializerOptions WorkflowJsonOptions = new(JsonSerializerDefaults.Web);

    public TimeProgressionService(
        IGameSessionService sessionService,
        IChampionshipService championshipService,
        ISeasonCalendarProvider calendarProvider,
        ISeasonCatalog seasonCatalog,
        IFinanceTimeProcessor financeProcessor,
        IDevelopmentTimeProcessor developmentProcessor,
        Application.Game.IContractTimeProcessor contractProcessor,
        ISeasonTransitionService seasonTransitionService,
        IContractRepository contractRepository,
        ICarRepository carRepository,
        IInboxService inboxService,
        TimeCheckpointPlanner checkpointPlanner,
        ITimeProgressionWorkflowRepository workflowRepository)
    {
        _sessionService = sessionService ?? throw new ArgumentNullException(nameof(sessionService));
        _championshipService = championshipService ?? throw new ArgumentNullException(nameof(championshipService));
        _calendarProvider = calendarProvider ?? throw new ArgumentNullException(nameof(calendarProvider));
        _seasonCatalog = seasonCatalog ?? throw new ArgumentNullException(nameof(seasonCatalog));
        _financeProcessor = financeProcessor ?? throw new ArgumentNullException(nameof(financeProcessor));
        _developmentProcessor = developmentProcessor ?? throw new ArgumentNullException(nameof(developmentProcessor));
        _contractProcessor = contractProcessor ?? throw new ArgumentNullException(nameof(contractProcessor));
        _seasonTransitionService = seasonTransitionService ?? throw new ArgumentNullException(nameof(seasonTransitionService));
        _contractRepository = contractRepository ?? throw new ArgumentNullException(nameof(contractRepository));
        _carRepository = carRepository ?? throw new ArgumentNullException(nameof(carRepository));
        _inboxService = inboxService ?? throw new ArgumentNullException(nameof(inboxService));
        _checkpointPlanner = checkpointPlanner ?? throw new ArgumentNullException(nameof(checkpointPlanner));
        _workflowRepository = workflowRepository ?? throw new ArgumentNullException(nameof(workflowRepository));
    }

    public async Task<AdvanceResult?> AdvanceAsync(Guid gameId, CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        if (session.Status == GameStatus.Failed)
            throw new InvalidOperationException("This save has ended because the team could not continue operations.");

        var (events, _) = await BuildTimelineAsync(session, ct).ConfigureAwait(false);
        var nextCheckpoint = FindNextBlockingCheckpoint(events, session);

        if (nextCheckpoint is null)
            return null;

        if (nextCheckpoint.Type == TimeCheckpointType.RaceWeekend)
        {
            throw new InvalidOperationException(
                "Race weekends must be resolved through the race weekend pipeline.");
        }

        return await AdvanceToCheckpointAsync(gameId, session, nextCheckpoint, isPostRaceFinalize: false, ct)
            .ConfigureAwait(false);
    }

    public async Task<AdvanceResult> AdvanceAfterRaceWeekendAsync(
        Guid gameId,
        int round,
        DateOnly raceDate,
        CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        if (session.Status == GameStatus.Failed)
            throw new InvalidOperationException("This save has ended because the team could not continue operations.");

        var (events, _) = await BuildTimelineAsync(session, ct).ConfigureAwait(false);
        var checkpoint = _checkpointPlanner.BuildBlockingTimeline(events)
            .FirstOrDefault(c => c.Type == TimeCheckpointType.RaceWeekend && c.Round == round)
            ?? new TimeCheckpoint(
                TimeCheckpointType.RaceWeekend,
                raceDate,
                $"Round {round}",
                IsBlocking: true,
                Round: round);

        return await AdvanceToCheckpointAsync(gameId, session, checkpoint, isPostRaceFinalize: true, ct)
            .ConfigureAwait(false);
    }

    public async Task<RaceWeekendPreparationResult> PrepareRaceWeekendAsync(
        Guid gameId,
        int round,
        CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        if (session.Status == GameStatus.Failed)
            throw new InvalidOperationException("The team can no longer continue to race because finances have failed.");

        var championship = await _championshipService.GetSnapshotAsync(gameId, ct).ConfigureAwait(false);
        var expectedRound = championship.NextRound ?? (championship.CurrentRound + 1);
        if (round != expectedRound)
        {
            throw new InvalidOperationException(
                $"Requested round {round} but the next expected round is {expectedRound}.");
        }

        var (events, _) = await BuildTimelineAsync(session, ct).ConfigureAwait(false);
        var checkpoint = _checkpointPlanner.BuildBlockingTimeline(events)
            .FirstOrDefault(c => c.Type == TimeCheckpointType.RaceWeekend && c.Round == round)
            ?? throw new InvalidOperationException($"No race weekend checkpoint found for round {round}.");

        if (session.CurrentDate == checkpoint.Date)
        {
            return new RaceWeekendPreparationResult(
                round,
                checkpoint.RaceId ?? 0,
                checkpoint.DisplayName,
                checkpoint.Date,
                null,
                AlreadyPrepared: true);
        }

        var advance = await AdvanceToCheckpointAsync(gameId, session, checkpoint, isPostRaceFinalize: false, ct)
            .ConfigureAwait(false);

        return new RaceWeekendPreparationResult(
            round,
            checkpoint.RaceId ?? 0,
            checkpoint.DisplayName,
            checkpoint.Date,
            advance,
            AlreadyPrepared: false);
    }

    public async Task<SeasonProgressInfo> GetProgressAsync(Guid gameId, CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");
        var championship = await _championshipService.GetSnapshotAsync(gameId, ct).ConfigureAwait(false);

        var (events, totalRounds) = await BuildTimelineAsync(session, ct).ConfigureAwait(false);

        var completed = new List<SeasonEvent>();
        var upcoming = new List<SeasonEvent>();
        SeasonEvent? nextEvent = null;

        foreach (var e in events)
        {
            if (IsCompleted(e, session))
            {
                completed.Add(e);
            }
            else if (nextEvent is null)
            {
                nextEvent = e;
            }
            else
            {
                upcoming.Add(e);
            }
        }

        return new SeasonProgressInfo(
            session.Phase,
            championship.CurrentRound,
            totalRounds,
            session.CurrentDate,
            nextEvent,
            upcoming,
            completed);
    }

    private async Task<(IReadOnlyList<SeasonEvent> Events, int TotalRounds)> BuildTimelineAsync(
        GameSession session,
        CancellationToken ct)
    {
        var calendar = await _calendarProvider.GetDatedCalendarAsync(session.CurrentSeasonId, ct)
            .ConfigureAwait(false);

        var season = await _seasonCatalog.FindByIdAsync(session.CurrentSeasonId, ct)
            .ConfigureAwait(false);

        var year = season?.Year ?? session.CurrentDate.Year;
        var events = SeasonEvent.BuildTimeline(calendar, year);
        var totalRounds = calendar.Count;

        return (events, totalRounds);
    }

    private TimeCheckpoint? FindNextBlockingCheckpoint(
        IReadOnlyList<SeasonEvent> events,
        GameSession session)
    {
        foreach (var checkpoint in _checkpointPlanner.BuildBlockingTimeline(events))
        {
            if (checkpoint.SourceEvent is not null && !IsCompleted(checkpoint.SourceEvent, session))
                return checkpoint;
        }

        return null;
    }

    private async Task<AdvanceResult> AdvanceToCheckpointAsync(
        Guid gameId,
        GameSession session,
        TimeCheckpoint targetCheckpoint,
        bool isPostRaceFinalize,
        CancellationToken ct)
    {
        var previousDate = session.CurrentDate;
        var workflowType = isPostRaceFinalize ? "PostRaceFinalize" : "Advance";
        var workflowKey = BuildWorkflowKey(previousDate, targetCheckpoint, isPostRaceFinalize);
        var existingWorkflow = await _workflowRepository.GetAsync(gameId, workflowKey, ct).ConfigureAwait(false);

        if (existingWorkflow is not null)
        {
            if (existingWorkflow.Status == TimeProgressionWorkflowStatus.Completed &&
                !string.IsNullOrWhiteSpace(existingWorkflow.CompletedResultJson))
            {
                var completed = JsonSerializer.Deserialize<AdvanceResult>(existingWorkflow.CompletedResultJson, WorkflowJsonOptions);
                if (completed is not null)
                    return completed;
            }

            if (existingWorkflow.Status == TimeProgressionWorkflowStatus.Failed &&
                existingWorkflow.FailureDisposition != TimeProgressionWorkflowFailureDisposition.RetrySafe)
            {
                throw new InvalidOperationException(
                    $"Progression workflow '{workflowKey}' is blocked because a prior attempt failed after side effects were applied: {existingWorkflow.FailureMessage}");
            }
        }

        await _workflowRepository.UpsertAsync(
            gameId,
            CreateWorkflowState(
                workflowKey,
                workflowType,
                previousDate,
                targetCheckpoint,
                TimeProgressionWorkflowStatus.InProgress,
                TimeProgressionWorkflowStage.LoadingPrerequisites,
                TimeProgressionWorkflowFailureDisposition.RetrySafe,
                null,
                0,
                null),
            ct).ConfigureAwait(false);

        var anyCheckpointProcessed = false;
        var currentStage = TimeProgressionWorkflowStage.LoadingPrerequisites;
        var processedCheckpointCount = 0;

        try
        {
            var playerContracts = await _contractRepository.GetByTeamIdAsync(gameId, session.TeamId, ct)
                .ConfigureAwait(false);
            var playerProjects = await _carRepository
                .GetProjectsForTeamAsync(gameId, session.TeamId, ProjectStatus.Active, ct)
                .ConfigureAwait(false);

            var crossedCheckpoints = _checkpointPlanner.ExpandCrossedCheckpoints(
                previousDate,
                targetCheckpoint.Date,
                playerContracts,
                playerProjects,
                targetCheckpoint);

            var processed = new List<ProcessedCheckpoint>();
            var completedProjects = new List<CompletedProjectAdvanceItem>();
            var contractAlerts = new List<ContractAdvanceAlert>();
            var warnings = new List<AdvanceWarning>();
            var financeSummary = new FinanceAdvanceSummary(
                0m,
                "$0",
                0m,
                "$0",
                0m,
                "$0",
                FinancialHealth.Healthy,
                false,
                false,
                null,
                []);

            foreach (var checkpoint in crossedCheckpoints)
            {
                anyCheckpointProcessed = true;
                currentStage = TimeProgressionWorkflowStage.ProcessingCheckpoints;
                switch (checkpoint.Type)
                {
                case TimeCheckpointType.SeasonStart:
                    if (session.Phase == SeasonPhase.PreSeason)
                        session.SetPhase(SeasonPhase.InSeason);
                    processed.Add(new ProcessedCheckpoint(checkpoint, "Season started."));
                    break;

                case TimeCheckpointType.MonthBoundary:
                    financeSummary = await _financeProcessor
                        .ProcessCheckpointAsync(gameId, previousDate, checkpoint, ct)
                        .ConfigureAwait(false);
                    processed.Add(new ProcessedCheckpoint(
                        checkpoint,
                        $"Monthly finance processed ({financeSummary.NetChangeDisplay}, treasury {financeSummary.TreasuryAfterDisplay})."));
                    break;

                case TimeCheckpointType.ContractDeadline:
                    var newAlerts = await _contractProcessor
                        .ProcessCheckpointAsync(gameId, previousDate, checkpoint, ct)
                        .ConfigureAwait(false);
                    contractAlerts.AddRange(newAlerts);
                    if (newAlerts.Count > 0)
                    {
                        processed.Add(new ProcessedCheckpoint(
                            checkpoint,
                            $"{newAlerts.Count} contract event(s) processed."));
                    }
                    break;

                case TimeCheckpointType.ProjectCompletion:
                    var projectItems = await _developmentProcessor
                        .ProcessCheckpointAsync(gameId, previousDate, checkpoint, ct)
                        .ConfigureAwait(false);
                    completedProjects.AddRange(projectItems);
                    if (projectItems.Count > 0)
                    {
                        processed.Add(new ProcessedCheckpoint(
                            checkpoint,
                            $"{projectItems.Count} development project(s) resolved."));
                    }
                    break;

                case TimeCheckpointType.RaceWeekend:
                    processed.Add(new ProcessedCheckpoint(
                        checkpoint,
                        isPostRaceFinalize ? "Race weekend finalized." : "Race weekend reached."));
                    break;

                case TimeCheckpointType.FinancialFailureGate:
                    financeSummary = await _financeProcessor
                        .ProcessCheckpointAsync(gameId, previousDate, checkpoint, ct)
                        .ConfigureAwait(false);
                    warnings.AddRange(await BuildFinancialWarningsAsync(
                        gameId,
                        session.TeamId,
                        financeSummary,
                        ct).ConfigureAwait(false));
                    if (financeSummary.PlayerFinancialHealth != FinancialHealth.Healthy)
                    {
                        processed.Add(new ProcessedCheckpoint(
                            checkpoint,
                            $"Financial health: {financeSummary.PlayerFinancialHealth}."));
                    }

                    if (financeSummary.OperationsFailed)
                    {
                        session.SetStatus(GameStatus.Failed);
                    }
                    break;

                case TimeCheckpointType.SeasonEnd:
                    if (session.Phase < SeasonPhase.PostSeason)
                        session.SetPhase(SeasonPhase.PostSeason);
                    warnings.AddRange(await _seasonTransitionService
                        .ProcessSeasonEndAsync(gameId, checkpoint.Date, ct)
                        .ConfigureAwait(false));
                    processed.Add(new ProcessedCheckpoint(checkpoint, "Season concluded."));
                    break;
                }

                processedCheckpointCount = processed.Count;

                await _workflowRepository.UpsertAsync(
                    gameId,
                    CreateWorkflowState(
                        workflowKey,
                        workflowType,
                        previousDate,
                        targetCheckpoint,
                        TimeProgressionWorkflowStatus.InProgress,
                        TimeProgressionWorkflowStage.ProcessingCheckpoints,
                        TimeProgressionWorkflowFailureDisposition.ManualRecoveryRequired,
                        null,
                        processedCheckpointCount,
                        null),
                    ct).ConfigureAwait(false);
            }

            if (targetCheckpoint.Date > session.CurrentDate)
                session.AdvanceTo(targetCheckpoint.Date);

            currentStage = TimeProgressionWorkflowStage.PersistingSession;
            await _workflowRepository.UpsertAsync(
                gameId,
                CreateWorkflowState(
                    workflowKey,
                    workflowType,
                    previousDate,
                    targetCheckpoint,
                    TimeProgressionWorkflowStatus.InProgress,
                    currentStage,
                    TimeProgressionWorkflowFailureDisposition.ManualRecoveryRequired,
                    null,
                    processedCheckpointCount,
                    null),
                ct).ConfigureAwait(false);

            await _sessionService.UpdateAsync(session, ct).ConfigureAwait(false);

            var sourceEvent = targetCheckpoint.SourceEvent ?? new SeasonEvent(
                targetCheckpoint.Type switch
                {
                    TimeCheckpointType.SeasonStart => SeasonEventType.SeasonStart,
                    TimeCheckpointType.SeasonEnd => SeasonEventType.SeasonEnd,
                    _ => SeasonEventType.RaceWeekend
                },
                targetCheckpoint.Date,
                targetCheckpoint.DisplayName,
                targetCheckpoint.Round,
                targetCheckpoint.RaceId,
                targetCheckpoint.IsBlocking);

            var result = new AdvanceResult(
                sourceEvent,
                previousDate,
                session.CurrentDate,
                targetCheckpoint,
                processed,
                financeSummary,
                completedProjects,
                contractAlerts,
                warnings,
                RequiresRaceWeekendNavigation: !isPostRaceFinalize && targetCheckpoint.Type == TimeCheckpointType.RaceWeekend,
                RequiresSeasonEndDebrief: targetCheckpoint.Type == TimeCheckpointType.SeasonEnd);

            await _workflowRepository.UpsertAsync(
                gameId,
                CreateWorkflowState(
                    workflowKey,
                    workflowType,
                    previousDate,
                    targetCheckpoint,
                    TimeProgressionWorkflowStatus.Completed,
                    TimeProgressionWorkflowStage.Completed,
                    TimeProgressionWorkflowFailureDisposition.RetrySafe,
                    null,
                    processedCheckpointCount,
                    JsonSerializer.Serialize(result, WorkflowJsonOptions)),
                ct).ConfigureAwait(false);

            return result;
        }
        catch (Exception ex)
        {
            var failureDisposition = anyCheckpointProcessed
                ? TimeProgressionWorkflowFailureDisposition.ManualRecoveryRequired
                : TimeProgressionWorkflowFailureDisposition.RetrySafe;

            await _workflowRepository.UpsertAsync(
                gameId,
                CreateWorkflowState(
                    workflowKey,
                    workflowType,
                    previousDate,
                    targetCheckpoint,
                    TimeProgressionWorkflowStatus.Failed,
                    currentStage,
                    failureDisposition,
                    ex.Message,
                    processedCheckpointCount,
                    null),
                ct).ConfigureAwait(false);

            throw;
        }
    }

    private static TimeProgressionWorkflowState CreateWorkflowState(
        string workflowKey,
        string workflowType,
        DateOnly previousDate,
        TimeCheckpoint targetCheckpoint,
        TimeProgressionWorkflowStatus status,
        TimeProgressionWorkflowStage stage,
        TimeProgressionWorkflowFailureDisposition failureDisposition,
        string? failureMessage,
        int processedCheckpointCount,
        string? completedResultJson) =>
        new(
            workflowKey,
            workflowType,
            previousDate,
            targetCheckpoint.Date,
            targetCheckpoint.Type.ToString(),
            targetCheckpoint.DisplayName,
            targetCheckpoint.Round,
            targetCheckpoint.RaceId,
            status,
            stage,
            failureDisposition,
            failureMessage,
            processedCheckpointCount,
            completedResultJson,
            DateTimeOffset.UtcNow);

    private static string BuildWorkflowKey(
        DateOnly previousDate,
        TimeCheckpoint targetCheckpoint,
        bool isPostRaceFinalize)
    {
        var round = targetCheckpoint.Round?.ToString() ?? "-";
        var raceId = targetCheckpoint.RaceId?.ToString() ?? "-";
        var suffix = isPostRaceFinalize ? "post-race" : "advance";
        return $"{suffix}:{previousDate:yyyy-MM-dd}:{targetCheckpoint.Type}:{targetCheckpoint.Date:yyyy-MM-dd}:{round}:{raceId}";
    }

    private async Task<IReadOnlyList<AdvanceWarning>> BuildFinancialWarningsAsync(
        Guid gameId,
        int teamId,
        FinanceAdvanceSummary financeSummary,
        CancellationToken ct)
    {
        if (financeSummary.PlayerFinancialHealth == FinancialHealth.Healthy && !financeSummary.OperationsFailed)
            return [];

        var warning = financeSummary.PlayerFinancialHealth switch
        {
            FinancialHealth.Warning => new AdvanceWarning(
                "Financial warning",
                financeSummary.RestrictionReason ?? "Treasury reserves are tightening. Future development and staffing decisions need care.",
                "Warning"),
            FinancialHealth.Critical => new AdvanceWarning(
                "Financial position critical",
                financeSummary.RestrictionReason ?? "The team is close to becoming unsustainable. Immediate spending restraint is required.",
                "Warning"),
            _ => new AdvanceWarning(
                "Team finances failed",
                financeSummary.RestrictionReason ?? "The treasury has run out. The team can no longer continue operations.",
                "Error")
        };

        await _inboxService.AddItemAsync(
            gameId,
            teamId,
            warning.Title,
            warning.Message,
            warning.Severity,
            "finances",
            ct).ConfigureAwait(false);

        return [warning];
    }

    private static bool IsCompleted(SeasonEvent e, GameSession session) => e.Type switch
    {
        SeasonEventType.SeasonStart => session.Phase >= SeasonPhase.InSeason,
        SeasonEventType.RaceWeekend => e.Round.HasValue && e.Round.Value <= session.CurrentRound,
        SeasonEventType.SeasonEnd => session.Phase >= SeasonPhase.PostSeason,
        _ => false
    };
}
