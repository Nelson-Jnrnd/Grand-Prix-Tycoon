using GrandPrixTycoon.Domain.Management.Finance;
using GrandPrixTycoon.Application.Game;

namespace GrandPrixTycoon.Application.Game.Finance;

public interface IFinanceService : IFinanceTimeProcessor
{
    Task<FinanceSummaryVm> GetSummaryAsync(Guid gameId, CancellationToken ct = default);

    Task<FinanceSnapshotVm> GetSnapshotAsync(Guid gameId, CancellationToken ct = default);

    Task<FinancePageViewModel> GetFinancePageAsync(Guid gameId, CancellationToken ct = default);

    Task ProcessRaceWeekendCostsAsync(Guid gameId, int round, string raceName, CancellationToken ct = default);

    Task RecordTransactionAsync(Guid gameId, int teamId, decimal amount,
        TransactionCategory category, string description, CancellationToken ct = default);
}
