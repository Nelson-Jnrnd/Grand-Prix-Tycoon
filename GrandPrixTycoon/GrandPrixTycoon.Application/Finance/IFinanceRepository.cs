using GrandPrixTycoon.Domain.Management.Finance;

namespace GrandPrixTycoon.Application.Finance;

public interface IFinanceRepository
{
    Task<TeamFinanceState?> GetStateAsync(Guid gameId, int teamId, CancellationToken ct = default);
    Task<IReadOnlyList<TeamFinanceState>> GetAllStatesAsync(Guid gameId, CancellationToken ct = default);
    Task UpsertStateAsync(Guid gameId, TeamFinanceState state, CancellationToken ct = default);

    Task AddTransactionAsync(Guid gameId, FinancialTransaction tx, CancellationToken ct = default);
    Task<IReadOnlyList<FinancialTransaction>> GetTransactionsAsync(Guid gameId, int teamId, int? limit = null, CancellationToken ct = default);
    Task<bool> ExistsTransactionAsync(Guid gameId, int teamId, TransactionCategory category, string referenceId, CancellationToken ct = default);

    Task AddObligationAsync(Guid gameId, RecurringObligation obligation, CancellationToken ct = default);
    Task<IReadOnlyList<RecurringObligation>> GetActiveObligationsAsync(Guid gameId, int teamId, CancellationToken ct = default);
    Task<RecurringObligation?> GetObligationByReferenceAsync(Guid gameId, int teamId, string referenceId, CancellationToken ct = default);
    Task UpdateObligationAsync(Guid gameId, RecurringObligation obligation, CancellationToken ct = default);
}
