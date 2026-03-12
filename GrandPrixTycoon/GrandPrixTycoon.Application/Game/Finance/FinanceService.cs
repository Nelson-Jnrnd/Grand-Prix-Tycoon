using GrandPrixTycoon.Application.Finance;
using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Application.Game.Rules;
using GrandPrixTycoon.Domain.Management.Finance;

namespace GrandPrixTycoon.Application.Game.Finance;

public sealed class FinanceService : IFinanceService
{
    private readonly IFinanceRepository _financeRepository;
    private readonly IGameSessionService _sessionService;
    private readonly ISeriesSlugResolver _slugResolver;

    public FinanceService(
        IFinanceRepository financeRepository,
        IGameSessionService sessionService,
        ISeriesSlugResolver slugResolver)
    {
        _financeRepository = financeRepository ?? throw new ArgumentNullException(nameof(financeRepository));
        _sessionService = sessionService ?? throw new ArgumentNullException(nameof(sessionService));
        _slugResolver = slugResolver ?? throw new ArgumentNullException(nameof(slugResolver));
    }

    public async Task<FinanceSummaryVm> GetSummaryAsync(Guid gameId, CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var state = await _financeRepository.GetStateAsync(gameId, session.TeamId, ct).ConfigureAwait(false);
        if (state is null)
            return new FinanceSummaryVm("$0", "flat", "No data");

        var obligations = await _financeRepository.GetActiveObligationsAsync(gameId, session.TeamId, ct).ConfigureAwait(false);
        var monthlyNet = obligations.Sum(o => o.MonthlyAmount);
        var forecastArrow = monthlyNet > 0 ? "up" : monthlyNet < 0 ? "down" : "flat";
        var budgetSpent = (int)(100 - state.BudgetRemainingPercent);

        return new FinanceSummaryVm(
            BalanceDisplay: FormatCurrency(state.Treasury),
            ForecastArrow: forecastArrow,
            BudgetSpentDisplay: $"{budgetSpent}% of season budget");
    }

    public async Task<FinanceSnapshotVm> GetSnapshotAsync(Guid gameId, CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var state = await _financeRepository.GetStateAsync(gameId, session.TeamId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"No finance state for team {session.TeamId}.");

        return new FinanceSnapshotVm(
            state.Treasury,
            FormatCurrency(state.Treasury),
            state.Health);
    }

    public async Task<FinancePageViewModel> GetFinancePageAsync(Guid gameId, CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var state = await _financeRepository.GetStateAsync(gameId, session.TeamId, ct).ConfigureAwait(false);
        var recentTx = await _financeRepository.GetTransactionsAsync(gameId, session.TeamId, limit: 20, ct).ConfigureAwait(false);
        var obligations = await _financeRepository.GetActiveObligationsAsync(gameId, session.TeamId, ct).ConfigureAwait(false);
        var allTx = await _financeRepository.GetTransactionsAsync(gameId, session.TeamId, ct: ct).ConfigureAwait(false);

        var categorySummaries = allTx
            .GroupBy(t => t.Category)
            .Select(g => new CategorySummaryVm(
                FormatCategoryName(g.Key),
                g.Sum(t => t.Amount),
                FormatCurrency(g.Sum(t => t.Amount))))
            .OrderByDescending(c => Math.Abs(c.Total))
            .ToList();

        var monthlyNet = obligations.Sum(o => o.MonthlyAmount);

        return new FinancePageViewModel(
            Treasury: state?.Treasury ?? 0,
            TreasuryDisplay: FormatCurrency(state?.Treasury ?? 0),
            SeasonBudget: state?.SeasonBudget ?? 0,
            BudgetSpentPercent: state is not null ? (int)(100 - state.BudgetRemainingPercent) : 0,
            Health: state?.Health ?? FinancialHealth.Healthy,
            MonthlyNetFlow: monthlyNet,
            MonthlyNetDisplay: FormatCurrency(monthlyNet),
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
        if (checkpoint.Type != TimeCheckpointType.MonthBoundary &&
            checkpoint.Type != TimeCheckpointType.FinancialFailureGate)
        {
            return await BuildAdvanceSummaryAsync(gameId, 0m, ct).ConfigureAwait(false);
        }

        decimal netChange = 0m;

        if (checkpoint.Type == TimeCheckpointType.MonthBoundary)
        {
            netChange = await ProcessMonthlyObligationsAsync(gameId, checkpoint.Date, ct)
                .ConfigureAwait(false);
        }

        var summary = await BuildAdvanceSummaryAsync(gameId, netChange, ct).ConfigureAwait(false);

        return checkpoint.Type == TimeCheckpointType.FinancialFailureGate
            ? summary with { NetChange = 0m, NetChangeDisplay = FormatCurrency(0m) }
            : summary;
    }

    private async Task<decimal> ProcessMonthlyObligationsAsync(
        Guid gameId,
        DateOnly checkpointDate,
        CancellationToken ct = default)
    {
        var states = await _financeRepository.GetAllStatesAsync(gameId, ct).ConfigureAwait(false);
        if (states.Count == 0)
            return 0m;

        var monthKey = checkpointDate.Year * 100 + checkpointDate.Month;
        var netChange = 0m;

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
                    $"{obligation.Name} ({checkpointDate:MMM yyyy})");

                await _financeRepository.AddTransactionAsync(gameId, tx, ct).ConfigureAwait(false);
                state.ApplyTransaction(obligation.MonthlyAmount);
                netChange += obligation.MonthlyAmount;
            }

            state.MarkMonthProcessed(checkpointDate);
            await _financeRepository.UpsertStateAsync(gameId, state, ct).ConfigureAwait(false);
        }

        return netChange;
    }

    public async Task<RaceWeekendFinanceEffect> ProcessRaceWeekendAsync(
        Guid gameId,
        RaceWeekendFinanceRequest request,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var slug = await _slugResolver.ResolveSlugAsync(session.SeriesId, ct).ConfigureAwait(false);
        var profile = SeriesEconomyProfiles.GetProfile(slug);
        var states = await _financeRepository.GetAllStatesAsync(gameId, ct).ConfigureAwait(false);
        var referenceId = $"race-weekend:{request.Round}:{request.RaceId}";
        var playerNetChange = 0m;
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
                $"Race weekend — R{request.Round} {request.RaceName}",
                ReferenceId: referenceId);

            await _financeRepository.AddTransactionAsync(gameId, tx, ct).ConfigureAwait(false);
            state.ApplyTransaction(cost);
            await _financeRepository.UpsertStateAsync(gameId, state, ct).ConfigureAwait(false);
            transactionsRecorded++;

            if (state.TeamId == session.TeamId)
                playerNetChange += cost;
        }

        return new RaceWeekendFinanceEffect(
            request.Round,
            request.RaceId,
            request.EventDate,
            transactionsRecorded,
            playerNetChange,
            FormatCurrency(playerNetChange));
    }

    public async Task RecordTransactionAsync(
        Guid gameId, int teamId, decimal amount,
        TransactionCategory category, string description, CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var state = await _financeRepository.GetStateAsync(gameId, teamId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"No finance state for team {teamId}.");

        var tx = new FinancialTransaction(
            Guid.NewGuid(), teamId, session.CurrentDate, amount, category, description);

        await _financeRepository.AddTransactionAsync(gameId, tx, ct).ConfigureAwait(false);
        state.ApplyTransaction(amount);
        await _financeRepository.UpsertStateAsync(gameId, state, ct).ConfigureAwait(false);
    }

    private async Task<FinanceAdvanceSummary> BuildAdvanceSummaryAsync(
        Guid gameId,
        decimal netChange,
        CancellationToken ct)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var state = await _financeRepository.GetStateAsync(gameId, session.TeamId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"No finance state for team {session.TeamId}.");

        return new FinanceAdvanceSummary(
            netChange,
            FormatCurrency(netChange),
            state.Health);
    }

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

    private static string FormatCurrency(decimal amount)
    {
        var abs = Math.Abs(amount);
        var sign = amount < 0 ? "-" : "+";
        if (amount == 0) sign = "";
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
}
