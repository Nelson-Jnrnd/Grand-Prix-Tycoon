using GrandPrixTycoon.Domain.Management.Contracts;

namespace GrandPrixTycoon.Application.Contracts
{
    public interface IContractRepository
    {
        Task<Contract?> GetByIdAsync(Guid id, CancellationToken ct = default);
        Task<IReadOnlyList<Contract>> GetAllAsync(CancellationToken ct = default);
        Task AddAsync(Contract contract, CancellationToken ct = default);
        Task UpdateAsync(Contract contract, CancellationToken ct = default);
    }
}
