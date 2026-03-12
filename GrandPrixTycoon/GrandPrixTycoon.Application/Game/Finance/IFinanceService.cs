using GrandPrixTycoon.Application.Game;
using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Domain.Management.Contracts;
using GrandPrixTycoon.Domain.Management.Finance;

namespace GrandPrixTycoon.Application.Game.Finance;

public interface IFinanceService : IFinanceTimeProcessor
{
    Task<FinanceSummaryVm> GetSummaryAsync(Guid gameId, CancellationToken ct = default);

    Task<FinanceSnapshotVm> GetSnapshotAsync(Guid gameId, CancellationToken ct = default);

    Task<FinancePageViewModel> GetFinancePageAsync(Guid gameId, CancellationToken ct = default);

    Task<RaceWeekendFinanceEffect> ProcessRaceWeekendAsync(
        Guid gameId,
        RaceWeekendFinanceRequest request,
        CancellationToken ct = default);

    Task EnsureCanCommitAsync(
        Guid gameId,
        decimal requiredAmount,
        string actionLabel,
        CancellationToken ct = default);

    Task SyncContractSalaryObligationAsync(
        Guid gameId,
        Contract contract,
        CancellationToken ct = default);

    Task RemoveContractSalaryObligationAsync(
        Guid gameId,
        Contract contract,
        CancellationToken ct = default);

    Task RecordTransactionAsync(Guid gameId, int teamId, decimal amount,
        TransactionCategory category, string description, DateOnly? effectiveDate = null,
        string? referenceId = null, CancellationToken ct = default);
}
