using GrandPrixTycoon.Application.Contracts;
using GrandPrixTycoon.Domain.Management.Contracts;

namespace GrandPrixTycoon.Infrastructure.Contracts
{
    [Obsolete("Use SqliteContractRepository instead.")]
    public sealed class JsonContractRepository : IContractRepository
    {
        public Task<Contract?> GetByIdAsync(Guid gameId, Guid contractId, CancellationToken ct = default)
            => throw new NotSupportedException("JsonContractRepository is obsolete. Use SqliteContractRepository.");

        public Task<IReadOnlyList<Contract>> GetByTeamIdAsync(Guid gameId, int teamId, CancellationToken ct = default)
            => throw new NotSupportedException("JsonContractRepository is obsolete. Use SqliteContractRepository.");

        public Task<IReadOnlyList<Contract>> GetAllAsync(Guid gameId, CancellationToken ct = default)
            => throw new NotSupportedException("JsonContractRepository is obsolete. Use SqliteContractRepository.");

        public Task AddAsync(Guid gameId, Contract contract, CancellationToken ct = default)
            => throw new NotSupportedException("JsonContractRepository is obsolete. Use SqliteContractRepository.");

        public Task UpdateAsync(Guid gameId, Contract contract, CancellationToken ct = default)
            => throw new NotSupportedException("JsonContractRepository is obsolete. Use SqliteContractRepository.");

        public Task DeleteAsync(Guid gameId, Guid contractId, CancellationToken ct = default)
            => throw new NotSupportedException("JsonContractRepository is obsolete. Use SqliteContractRepository.");
    }
}
