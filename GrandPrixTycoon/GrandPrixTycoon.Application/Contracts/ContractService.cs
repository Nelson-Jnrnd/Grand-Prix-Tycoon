using GrandPrixTycoon.Domain.Management.Contracts;

namespace GrandPrixTycoon.Application.Contracts
{
    public sealed class ContractService
    {
        private readonly IContractRepository _repository;

        public ContractService(IContractRepository repository)
        {
            _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        }

        public async Task<ContractDto> CreateContractAsync(Guid gameId, CreateContractRequest request, CancellationToken ct = default)
        {
            var contract = new Contract(
                request.TeamId,
                request.TeamName,
                request.PersonPageId,
                request.PersonName,
                request.Role,
                request.StartDate,
                request.EndDate,
                request.SalaryPerYear);
            await _repository.AddAsync(gameId, contract, ct).ConfigureAwait(false);
            return ContractDto.FromDomain(contract);
        }

        public async Task<ContractDto?> GetByIdAsync(Guid gameId, Guid contractId, CancellationToken ct = default)
        {
            var contract = await _repository.GetByIdAsync(gameId, contractId, ct).ConfigureAwait(false);
            return contract is null ? null : ContractDto.FromDomain(contract);
        }

        public async Task<IReadOnlyList<ContractDto>> GetAllAsync(Guid gameId, CancellationToken ct = default)
        {
            var contracts = await _repository.GetAllAsync(gameId, ct).ConfigureAwait(false);
            return contracts.Select(ContractDto.FromDomain).ToList();
        }

        public async Task<ContractDto?> AddExitClauseAsync(Guid gameId, Guid contractId, AddExitClauseRequest request, CancellationToken ct = default)
        {
            var contract = await _repository.GetByIdAsync(gameId, contractId, ct).ConfigureAwait(false);
            if (contract is null)
                return null;

            contract.AddExitClause(request.Name, request.InvokedBy, new AlwaysTrueCondition(), request.NoticePeriodMonths);
            await _repository.UpdateAsync(gameId, contract, ct).ConfigureAwait(false);
            return ContractDto.FromDomain(contract);
        }

        public async Task<ContractDto?> RemoveExitClauseAsync(Guid gameId, Guid contractId, Guid exitClauseId, CancellationToken ct = default)
        {
            var contract = await _repository.GetByIdAsync(gameId, contractId, ct).ConfigureAwait(false);
            if (contract is null)
                return null;

            var removed = contract.RemoveExitClause(exitClauseId);
            if (!removed)
                return ContractDto.FromDomain(contract);

            await _repository.UpdateAsync(gameId, contract, ct).ConfigureAwait(false);
            return ContractDto.FromDomain(contract);
        }
    }
}
