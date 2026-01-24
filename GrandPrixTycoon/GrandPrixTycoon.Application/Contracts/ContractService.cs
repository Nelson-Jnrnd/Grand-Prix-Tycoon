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

        public async Task<ContractDto> CreateContractAsync(CreateContractRequest request, CancellationToken ct = default)
        {
            var contract = new Contract(request.StartDate, request.EndDate, request.SalaryPerYear, request.PartyA, request.PartyB);
            await _repository.AddAsync(contract, ct).ConfigureAwait(false);
            return ContractDto.FromDomain(contract);
        }

        public async Task<ContractDto?> GetByIdAsync(Guid id, CancellationToken ct = default)
        {
            var contract = await _repository.GetByIdAsync(id, ct).ConfigureAwait(false);
            return contract is null ? null : ContractDto.FromDomain(contract);
        }

        public async Task<IReadOnlyList<ContractDto>> GetAllAsync(CancellationToken ct = default)
        {
            var contracts = await _repository.GetAllAsync(ct).ConfigureAwait(false);
            return contracts.Select(ContractDto.FromDomain).ToList();
        }

        public async Task<ContractDto?> AddExitClauseAsync(Guid contractId, AddExitClauseRequest request, CancellationToken ct = default)
        {
            var contract = await _repository.GetByIdAsync(contractId, ct).ConfigureAwait(false);
            if (contract is null)
                return null;

            contract.AddExitClause(request.Name, request.InvokedBy, new AlwaysTrueCondition(), request.NoticePeriodMonths);
            await _repository.UpdateAsync(contract, ct).ConfigureAwait(false);
            return ContractDto.FromDomain(contract);
        }

        public async Task<ContractDto?> RemoveExitClauseAsync(Guid contractId, Guid exitClauseId, CancellationToken ct = default)
        {
            var contract = await _repository.GetByIdAsync(contractId, ct).ConfigureAwait(false);
            if (contract is null)
                return null;

            var removed = contract.RemoveExitClause(exitClauseId);
            if (!removed)
                return ContractDto.FromDomain(contract);

            await _repository.UpdateAsync(contract, ct).ConfigureAwait(false);
            return ContractDto.FromDomain(contract);
        }
    }
}
