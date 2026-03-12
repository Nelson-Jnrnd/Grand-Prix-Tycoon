using GrandPrixTycoon.Domain.Management.Finance;

namespace GrandPrixTycoon.Application.Game.Finance;

public interface IFinanceService
{
    Task<FinanceSummaryVm> GetSummaryAsync(Guid gameId, CancellationToken ct = default);

    Task<FinanceSnapshotVm> GetSnapshotAsync(Guid gameId, CancellationToken ct = default);

    Task<FinancePageViewModel> GetFinancePageAsync(Guid gameId, CancellationToken ct = default);

    Task ProcessMonthlyObligationsAsync(Guid gameId, DateOnly previousDate, DateOnly currentDate, CancellationToken ct = default);

    Task ProcessRaceWeekendCostsAsync(Guid gameId, int round, string raceName, CancellationToken ct = default);

    Task RecordTransactionAsync(Guid gameId, int teamId, decimal amount,
        TransactionCategory category, string description, CancellationToken ct = default);
}
