using GrandPrixTycoon.Application.Finance;
using GrandPrixTycoon.Application.Game.Car;
using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Application.Game.Rules;
using GrandPrixTycoon.Domain.Game;
using GrandPrixTycoon.Domain.Management.Car;
using GrandPrixTycoon.Domain.Management.Contracts;
using GrandPrixTycoon.Domain.Management.Finance;

namespace GrandPrixTycoon.Application.Game.Finance;

public sealed class FinanceService : IFinanceService
{
    private readonly IFinanceRepository _financeRepository;
    private readonly IGameSessionService _sessionService;
    private readonly ISeriesSlugResolver _slugResolver;
    private readonly ICarRepository _carRepository;

    public FinanceService(
        IFinanceRepository financeRepository,
        IGameSessionService sessionService,
        ISeriesSlugResolver slugResolver,
        ICarRepository carRepository)
    {
        _financeRepository = financeRepository ?? throw new ArgumentNullException(nameof(financeRepository));
        _sessionService = sessionService ?? throw new ArgumentNullException(nameof(sessionService));
        _slugResolver = slugResolver ?? throw new ArgumentNullException(nameof(slugResolver));
        _carRepository = carRepository ?? throw new ArgumentNullException(nameof(carRepository));
    }

    public async Task<FinanceSummaryVm> GetSummaryAsync(Guid gameId, CancellationToken ct = default)
    {
        var snapshot = await GetSnapshotAsync(gameId, ct).ConfigureAwait(false);
        var forecastArrow = snapshot.MonthlyNetFlow > 0 ? "up" : snapshot.MonthlyNetFlow < 0 ? "down" : "flat";
        var state = await GetPlayerStateAsync(gameId, ct).ConfigureAwait(false);
        var budgetSpent = (int)(100 - state.BudgetRemainingPercent);

        return new FinanceSummaryVm(
            BalanceDisplay: snapshot.TreasuryDisplay,
            ForecastArrow: forecastArrow,
            BudgetSpentDisplay: $"{budgetSpent}% of season budget",
            IsAvailable: true,
            UnavailableReason: null);
    }

    public async Task<FinanceSnapshotVm> GetSnapshotAsync(Guid gameId, CancellationToken ct = default)
    {
        var session = await GetSessionAsync(gameId, ct).ConfigureAwait(false);
        var state = await GetPlayerStateAsync(gameId, ct).ConfigureAwait(false);
        var obligations = await _financeRepository.GetActiveObligationsAsync(gameId, session.TeamId, ct).ConfigureAwait(false);
        var projects = await _carRepository
            .GetProjectsForTeamAsync(gameId, session.TeamId, ProjectStatus.Active, ct)
            .ConfigureAwait(false);

        var monthlyNet = obligations.Sum(o => o.MonthlyAmount);
        var committedDevelopmentSpend = projects.Sum(GetRemainingCommittedSpend);
        var assessment = AssessRestrictions(state, obligations, committedDevelopmentSpend);

        return new FinanceSnapshotVm(
            state.Treasury,
            FormatCurrency(state.Treasury),
            state.Health,
            monthlyNet,
            FormatCurrency(monthlyNet),
            committedDevelopmentSpend,
            FormatCurrency(-committedDevelopmentSpend),
            assessment.RestrictsDiscretionarySpending,
            assessment.OperationsFailed,
            assessment.Reason);
    }

    public async Task<FinancePageViewModel> GetFinancePageAsync(Guid gameId, CancellationToken ct = default)
    {
        var session = await GetSessionAsync(gameId, ct).ConfigureAwait(false);
        var state = await _financeRepository.GetStateAsync(gameId, session.TeamId, ct).ConfigureAwait(false);
        var recentTx = await _financeRepository.GetTransactionsAsync(gameId, session.TeamId, limit: 20, ct).ConfigureAwait(false);
        var obligations = await _financeRepository.GetActiveObligationsAsync(gameId, session.TeamId, ct).ConfigureAwait(false);
        var allTx = await _financeRepository.GetTransactionsAsync(gameId, session.TeamId, ct: ct).ConfigureAwait(false);
        var projects = await _carRepository
            .GetProjectsForTeamAsync(gameId, session.TeamId, ProjectStatus.Active, ct)
            .ConfigureAwait(false);

        var categorySummaries = allTx
            .GroupBy(t => t.Category)
            .Select(g => new CategorySummaryVm(
                FormatCategoryName(g.Key),
                g.Sum(t => t.Amount),
                FormatCurrency(g.Sum(t => t.Amount))))
            .OrderByDescending(c => Math.Abs(c.Total))
            .ToList();

        var monthlyNet = obligations.Sum(o => o.MonthlyAmount);
        var committedDevelopmentSpend = projects.Sum(GetRemainingCommittedSpend);
        var assessment = state is null
            ? new FinanceRestrictionAssessment(false, false, null)
            : AssessRestrictions(state, obligations, committedDevelopmentSpend);

        return new FinancePageViewModel(
            Treasury: state?.Treasury ?? 0,
            TreasuryDisplay: FormatCurrency(state?.Treasury ?? 0),
            SeasonBudget: state?.SeasonBudget ?? 0,
            BudgetSpentPercent: state is not null ? (int)(100 - state.BudgetRemainingPercent) : 0,
            Health: state?.Health ?? FinancialHealth.Healthy,
            MonthlyNetFlow: monthlyNet,
            MonthlyNetDisplay: FormatCurrency(monthlyNet),
            CommittedDevelopmentSpend: committedDevelopmentSpend,
            CommittedDevelopmentSpendDisplay: FormatCurrency(-committedDevelopmentSpend),
            RestrictsDiscretionarySpending: assessment.RestrictsDiscretionarySpending,
            OperationsFailed: assessment.OperationsFailed,
            RestrictionReason: assessment.Reason,
            RecentTransactions: recentTx.Select(MapTransaction).ToList(),
            CategorySummaries: categorySummaries,
            Obligations: obligations.Select(MapObligation).ToList());
    }

    public async Task<FinanceAdvanceSummary> ProcessCheckpointAsync(
        Guid gameId,
        DateOnly previousDate,
        TimeCheckpoint checkpoint,
        CancellationToken ct = default)
    {
        var session = await GetSessionAsync(gameId, ct).ConfigureAwait(false);
        var playerState = await GetPlayerStateAsync(gameId, ct).ConfigureAwait(false);
        var treasuryBefore = playerState.Treasury;
        IReadOnlyList<FinanceAdvanceItem> items = [];

        if (checkpoint.Type == TimeCheckpointType.MonthBoundary)
        {
            items = await ProcessMonthlyObligationsAsync(gameId, checkpoint.Date, session.TeamId, ct)
                .ConfigureAwait(false);
        }
        else if (checkpoint.Type != TimeCheckpointType.FinancialFailureGate)
        {
            return await BuildAdvanceSummaryAsync(gameId, treasuryBefore, [], ct).ConfigureAwait(false);
        }

        return await BuildAdvanceSummaryAsync(gameId, treasuryBefore, items, ct).ConfigureAwait(false);
    }

    public async Task<RaceWeekendFinanceEffect> ProcessRaceWeekendAsync(
        Guid gameId,
        RaceWeekendFinanceRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var session = await GetSessionAsync(gameId, ct).ConfigureAwait(false);
        var playerState = await GetPlayerStateAsync(gameId, ct).ConfigureAwait(false);
        var treasuryBefore = playerState.Treasury;
        var slug = await _slugResolver.ResolveSlugAsync(session.SeriesId, ct).ConfigureAwait(false);
        var profile = SeriesEconomyProfiles.GetProfile(slug);
        var states = await _financeRepository.GetAllStatesAsync(gameId, ct).ConfigureAwait(false);
        var referenceId = $"race-weekend:{request.Round}:{request.RaceId}";
        var playerItems = new List<FinanceAdvanceItem>();
        var transactionsRecorded = 0;

        foreach (var state in states)
        {
            if (await _financeRepository
                    .ExistsTransactionAsync(
                        gameId,
                        state.TeamId,
                        TransactionCategory.RaceWeekendCost,
                        referenceId,
                        ct)
                    .ConfigureAwait(false))
            {
                continue;
            }

            var cost = -profile.RaceWeekendCostPerEvent;
            var tx = new FinancialTransaction(
                Guid.NewGuid(),
                state.TeamId,
                request.EventDate,
                cost,
                TransactionCategory.RaceWeekendCost,
                $"Race weekend - R{request.Round} {request.RaceName}",
                ReferenceId: referenceId);

            await _financeRepository.AddTransactionAsync(gameId, tx, ct).ConfigureAwait(false);
            state.ApplyTransaction(cost);
            await _financeRepository.UpsertStateAsync(gameId, state, ct).ConfigureAwait(false);
            transactionsRecorded++;

            if (state.TeamId == session.TeamId)
            {
                playerItems.Add(new FinanceAdvanceItem(
                    $"Weekend operating cost - {request.RaceName}",
                    FormatCategoryName(TransactionCategory.RaceWeekendCost),
                    cost,
                    FormatCurrency(cost),
                    Mandatory: true));
            }
        }

        var summary = await BuildAdvanceSummaryAsync(gameId, treasuryBefore, playerItems, ct).ConfigureAwait(false);

        return new RaceWeekendFinanceEffect(
            request.Round,
            request.RaceId,
            request.EventDate,
            transactionsRecorded,
            summary.NetChange,
            summary.NetChangeDisplay,
            summary.TreasuryBefore,
            summary.TreasuryBeforeDisplay,
            summary.TreasuryAfter,
            summary.TreasuryAfterDisplay,
            summary.PlayerFinancialHealth,
            summary.RestrictsDiscretionarySpending,
            summary.OperationsFailed,
            summary.RestrictionReason,
            summary.Items);
    }

    public async Task EnsureCanCommitAsync(
        Guid gameId,
        decimal requiredAmount,
        string actionLabel,
        CancellationToken ct = default)
    {
        if (requiredAmount <= 0)
            return;

        var snapshot = await GetSnapshotAsync(gameId, ct).ConfigureAwait(false);
        if (snapshot.OperationsFailed)
        {
            throw new InvalidOperationException(
                snapshot.RestrictionReason ?? "Team finances have failed. Operations can no longer continue.");
        }

        if (snapshot.RestrictsDiscretionarySpending)
        {
            throw new InvalidOperationException(
                snapshot.RestrictionReason ?? $"Treasury must be protected before committing to {actionLabel}.");
        }

        if (snapshot.Treasury < requiredAmount)
        {
            throw new InvalidOperationException(
                $"Not enough treasury for {actionLabel} ({FormatCurrency(-requiredAmount)} required).");
        }
    }

    public async Task SyncContractSalaryObligationAsync(
        Guid gameId,
        Contract contract,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(contract);

        var category = IsDriverRole(contract.Role)
            ? TransactionCategory.DriverSalary
            : TransactionCategory.StaffSalary;
        var referenceId = BuildContractSalaryReference(contract.Id);
        var monthlyAmount = -(contract.SalaryPerYear / 12m);
        var obligationName = $"{contract.Role} Salary - {contract.PersonName}";
        var existing = await _financeRepository
            .GetObligationByReferenceAsync(gameId, contract.TeamId, referenceId, ct)
            .ConfigureAwait(false);

        if (existing is null)
        {
            var obligation = new RecurringObligation(
                Guid.NewGuid(),
                contract.TeamId,
                obligationName,
                monthlyAmount,
                category,
                contract.StartDate,
                contract.EndDate,
                referenceId);

            await _financeRepository.AddObligationAsync(gameId, obligation, ct).ConfigureAwait(false);
            return;
        }

        var updated = new RecurringObligation(
            existing.Id,
            contract.TeamId,
            obligationName,
            monthlyAmount,
            category,
            contract.StartDate,
            contract.EndDate,
            referenceId,
            existing.IsActive);

        await _financeRepository.UpdateObligationAsync(gameId, updated, ct).ConfigureAwait(false);
    }

    public async Task RemoveContractSalaryObligationAsync(
        Guid gameId,
        Contract contract,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(contract);

        var existing = await _financeRepository
            .GetObligationByReferenceAsync(gameId, contract.TeamId, BuildContractSalaryReference(contract.Id), ct)
            .ConfigureAwait(false);

        if (existing is null || !existing.IsActive)
            return;

        existing.Deactivate();
        await _financeRepository.UpdateObligationAsync(gameId, existing, ct).ConfigureAwait(false);
    }

    public async Task RecordTransactionAsync(
        Guid gameId,
        int teamId,
        decimal amount,
        TransactionCategory category,
        string description,
        DateOnly? effectiveDate = null,
        string? referenceId = null,
        CancellationToken ct = default)
    {
        var session = await GetSessionAsync(gameId, ct).ConfigureAwait(false);
        var state = await _financeRepository.GetStateAsync(gameId, teamId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"No finance state for team {teamId}.");

        var tx = new FinancialTransaction(
            Guid.NewGuid(),
            teamId,
            effectiveDate ?? session.CurrentDate,
            amount,
            category,
            description,
            referenceId);

        await _financeRepository.AddTransactionAsync(gameId, tx, ct).ConfigureAwait(false);
        state.ApplyTransaction(amount);
        await _financeRepository.UpsertStateAsync(gameId, state, ct).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<FinanceAdvanceItem>> ProcessMonthlyObligationsAsync(
        Guid gameId,
        DateOnly checkpointDate,
        int playerTeamId,
        CancellationToken ct = default)
    {
        var states = await _financeRepository.GetAllStatesAsync(gameId, ct).ConfigureAwait(false);
        if (states.Count == 0)
            return [];

        var monthKey = checkpointDate.Year * 100 + checkpointDate.Month;
        var playerItems = new List<FinanceAdvanceItem>();

        foreach (var state in states)
        {
            var obligations = await _financeRepository.GetActiveObligationsAsync(gameId, state.TeamId, ct).ConfigureAwait(false);
            if (obligations.Count == 0)
            {
                if (state.LastProcessedMonthKey < monthKey)
                {
                    state.MarkMonthProcessed(checkpointDate);
                    await _financeRepository.UpsertStateAsync(gameId, state, ct).ConfigureAwait(false);
                }

                continue;
            }

            if (state.LastProcessedMonthKey >= monthKey)
                continue;

            foreach (var obligation in obligations)
            {
                if (!obligation.IsActiveOn(checkpointDate))
                    continue;

                var tx = new FinancialTransaction(
                    Guid.NewGuid(),
                    state.TeamId,
                    checkpointDate,
                    obligation.MonthlyAmount,
                    obligation.Category,
                    $"{obligation.Name} ({checkpointDate:MMM yyyy})",
                    obligation.ReferenceId is not null ? $"{obligation.ReferenceId}:{monthKey}" : null);

                await _financeRepository.AddTransactionAsync(gameId, tx, ct).ConfigureAwait(false);
                state.ApplyTransaction(obligation.MonthlyAmount);

                if (state.TeamId == playerTeamId)
                {
                    playerItems.Add(new FinanceAdvanceItem(
                        obligation.Name,
                        FormatCategoryName(obligation.Category),
                        obligation.MonthlyAmount,
                        FormatCurrency(obligation.MonthlyAmount),
                        Mandatory: true));
                }
            }

            state.MarkMonthProcessed(checkpointDate);
            await _financeRepository.UpsertStateAsync(gameId, state, ct).ConfigureAwait(false);
        }

        return playerItems;
    }

    private async Task<FinanceAdvanceSummary> BuildAdvanceSummaryAsync(
        Guid gameId,
        decimal treasuryBefore,
        IReadOnlyList<FinanceAdvanceItem> items,
        CancellationToken ct)
    {
        var snapshot = await GetSnapshotAsync(gameId, ct).ConfigureAwait(false);
        var netChange = snapshot.Treasury - treasuryBefore;

        return new FinanceAdvanceSummary(
            treasuryBefore,
            FormatCurrency(treasuryBefore),
            snapshot.Treasury,
            snapshot.TreasuryDisplay,
            netChange,
            FormatCurrency(netChange),
            snapshot.Health,
            snapshot.RestrictsDiscretionarySpending,
            snapshot.OperationsFailed,
            snapshot.RestrictionReason,
            items);
    }

    private async Task<GameSession> GetSessionAsync(Guid gameId, CancellationToken ct)
    {
        return await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");
    }

    private async Task<TeamFinanceState> GetPlayerStateAsync(Guid gameId, CancellationToken ct)
    {
        var session = await GetSessionAsync(gameId, ct).ConfigureAwait(false);
        return await _financeRepository.GetStateAsync(gameId, session.TeamId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"No finance state for team {session.TeamId}.");
    }

    private static FinanceRestrictionAssessment AssessRestrictions(
        TeamFinanceState state,
        IReadOnlyList<RecurringObligation> obligations,
        decimal committedDevelopmentSpend)
    {
        var monthlyMandatoryOutflow = obligations
            .Where(o => o.MonthlyAmount < 0)
            .Sum(o => Math.Abs(o.MonthlyAmount));
        var monthlyMandatoryIncome = obligations
            .Where(o => o.MonthlyAmount > 0)
            .Sum(o => o.MonthlyAmount);
        var monthlyNet = monthlyMandatoryIncome - monthlyMandatoryOutflow;
        var nextMandatoryExposure = Math.Max(0m, monthlyMandatoryOutflow - monthlyMandatoryIncome) + committedDevelopmentSpend;

        if (state.Treasury <= 0)
        {
            return new FinanceRestrictionAssessment(
                RestrictsDiscretionarySpending: true,
                OperationsFailed: true,
                "The treasury has run dry. Mandatory operations can no longer be sustained.");
        }

        if (state.Health == FinancialHealth.Critical || state.Treasury <= nextMandatoryExposure)
        {
            return new FinanceRestrictionAssessment(
                RestrictsDiscretionarySpending: true,
                OperationsFailed: false,
                "Treasury reserves must be protected to cover mandatory operations.");
        }

        if (state.Health == FinancialHealth.Warning && monthlyNet < 0)
        {
            return new FinanceRestrictionAssessment(
                RestrictsDiscretionarySpending: false,
                OperationsFailed: false,
                "Monthly cash flow is negative. Reserve management is becoming important.");
        }

        return new FinanceRestrictionAssessment(false, false, null);
    }

    private static decimal GetRemainingCommittedSpend(DevelopmentProject project) =>
        Math.Max(0m, project.EstimatedCost - project.ActualCostSoFar);

    private static TransactionVm MapTransaction(FinancialTransaction tx) => new(
        tx.Date,
        tx.Description,
        FormatCurrency(tx.Amount),
        tx.IsIncome,
        FormatCategoryName(tx.Category));

    private static ObligationVm MapObligation(RecurringObligation o) => new(
        o.Name,
        $"{FormatCurrency(o.MonthlyAmount)}/mo",
        o.IsIncome,
        FormatCategoryName(o.Category));

    public static string BuildContractSalaryReference(Guid contractId) => $"contract-salary:{contractId}";

    private static bool IsDriverRole(string role) =>
        role.Contains("Driver", StringComparison.OrdinalIgnoreCase);

    private static string FormatCurrency(decimal amount)
    {
        var abs = Math.Abs(amount);
        var sign = amount < 0 ? "-" : amount > 0 ? "+" : string.Empty;
        var formatted = abs >= 1_000_000m
            ? $"${abs / 1_000_000m:0.#}M"
            : abs >= 1_000m
                ? $"${abs / 1_000m:0.#}K"
                : $"${abs:0}";
        return sign + formatted;
    }

    private static string FormatCategoryName(TransactionCategory category) => category switch
    {
        TransactionCategory.SponsorIncome => "Sponsor Income",
        TransactionCategory.PrizeMoney => "Prize Money",
        TransactionCategory.OtherIncome => "Other Income",
        TransactionCategory.DriverSalary => "Driver Salaries",
        TransactionCategory.StaffSalary => "Staff Salaries",
        TransactionCategory.OperatingCost => "Operating Costs",
        TransactionCategory.RaceWeekendCost => "Race Weekend Costs",
        TransactionCategory.DevelopmentSpending => "Development",
        TransactionCategory.OtherExpense => "Other Expenses",
        _ => category.ToString()
    };

    private sealed record FinanceRestrictionAssessment(
        bool RestrictsDiscretionarySpending,
        bool OperationsFailed,
        string? Reason);
}
