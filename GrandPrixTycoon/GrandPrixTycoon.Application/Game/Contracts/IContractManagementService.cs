namespace GrandPrixTycoon.Application.Game.Contracts
{
    public interface IContractManagementService
    {
        Task<ContractIndexViewModel> GetContractsForTeamAsync(Guid gameId, CancellationToken ct = default);
        Task<ContractDetailViewModel?> GetContractDetailAsync(Guid gameId, Guid contractId, CancellationToken ct = default);
        Task RenewContractAsync(Guid gameId, RenewContractRequest request, CancellationToken ct = default);
        Task AddExitClauseAsync(Guid gameId, Guid contractId, AddExitClauseToContractRequest request, CancellationToken ct = default);
        Task AddBonusClauseAsync(Guid gameId, Guid contractId, AddBonusClauseToContractRequest request, CancellationToken ct = default);
        Task InvokeExitClauseAsync(Guid gameId, Guid contractId, Guid exitClauseId, CancellationToken ct = default);
        Task CreateContractAsync(Guid gameId, GrandPrixTycoon.Application.Contracts.CreateContractRequest request, CancellationToken ct = default);
    }
}
