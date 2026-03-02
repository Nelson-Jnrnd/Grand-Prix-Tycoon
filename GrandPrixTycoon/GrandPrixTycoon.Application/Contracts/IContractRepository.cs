using GrandPrixTycoon.Domain.Management.Contracts;

namespace GrandPrixTycoon.Application.Contracts
{
    public interface IContractRepository
    {
        Task<Contract?> GetByIdAsync(Guid gameId, Guid contractId, CancellationToken ct = default);
        Task<IReadOnlyList<Contract>> GetByTeamIdAsync(Guid gameId, int teamId, CancellationToken ct = default);
        Task<IReadOnlyList<Contract>> GetAllAsync(Guid gameId, CancellationToken ct = default);
        Task AddAsync(Guid gameId, Contract contract, CancellationToken ct = default);
        Task UpdateAsync(Guid gameId, Contract contract, CancellationToken ct = default);
        Task DeleteAsync(Guid gameId, Guid contractId, CancellationToken ct = default);
    }
}
