using GrandPrixTycoon.Application.Contracts;
using GrandPrixTycoon.Application.Game.Finance;
using GrandPrixTycoon.Domain.Management.Contracts;

namespace GrandPrixTycoon.Application.Game.Contracts
{
    public sealed class ContractManagementService : IContractManagementService
    {
        private readonly IGameSessionService _sessionService;
        private readonly IContractRepository _contractRepository;
        private readonly IFinanceService _financeService;

        public ContractManagementService(
            IGameSessionService sessionService,
            IContractRepository contractRepository,
            IFinanceService financeService)
        {
            _sessionService = sessionService ?? throw new ArgumentNullException(nameof(sessionService));
            _contractRepository = contractRepository ?? throw new ArgumentNullException(nameof(contractRepository));
            _financeService = financeService ?? throw new ArgumentNullException(nameof(financeService));
        }

        public async Task<ContractIndexViewModel> GetContractsForTeamAsync(Guid gameId, CancellationToken ct = default)
        {
            var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
                ?? throw new InvalidOperationException($"Game session {gameId} not found.");

            var contracts = await _contractRepository.GetByTeamIdAsync(gameId, session.TeamId, ct).ConfigureAwait(false);
            var today = session.CurrentDate;

            var summaries = contracts
                .Select(c => ToSummaryVm(c, today))
                .OrderBy(c => c.DaysUntilExpiry)
                .ToList();

            return new ContractIndexViewModel(summaries);
        }

        public async Task<ContractDetailViewModel?> GetContractDetailAsync(Guid gameId, Guid contractId, CancellationToken ct = default)
        {
            var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
                ?? throw new InvalidOperationException($"Game session {gameId} not found.");

            var contract = await _contractRepository.GetByIdAsync(gameId, contractId, ct).ConfigureAwait(false);
            if (contract is null) return null;

            var today = session.CurrentDate;
            var days = contract.EndDate.DayNumber - today.DayNumber;

            var canTerminate = contract.ExitClauses.Any(c => c.Condition is AlwaysTrueCondition);

            return new ContractDetailViewModel(
                contract.Id,
                contract.PersonName,
                contract.Role,
                contract.TeamName,
                contract.StartDate,
                contract.EndDate,
                contract.SalaryPerYear,
                days,
                contract.ExitClauses.Select(MapExitClause).ToList(),
                contract.BonusClauses.Select(MapBonusClause).ToList(),
                contract.ExtensionClause is null ? null : MapExtensionClause(contract.ExtensionClause),
                CanRenew: true,
                CanTerminate: canTerminate);
        }

        public async Task RenewContractAsync(Guid gameId, RenewContractRequest request, CancellationToken ct = default)
        {
            var contract = await _contractRepository.GetByIdAsync(gameId, request.ContractId, ct).ConfigureAwait(false)
                ?? throw new InvalidOperationException($"Contract {request.ContractId} not found.");

            contract.Renew(request.NewEndDate, request.NewSalaryPerYear);
            await _contractRepository.UpdateAsync(gameId, contract, ct).ConfigureAwait(false);
            await _financeService.SyncContractSalaryObligationAsync(gameId, contract, ct).ConfigureAwait(false);
        }

        public async Task AddExitClauseAsync(Guid gameId, Guid contractId, AddExitClauseToContractRequest request, CancellationToken ct = default)
        {
            var contract = await _contractRepository.GetByIdAsync(gameId, contractId, ct).ConfigureAwait(false)
                ?? throw new InvalidOperationException($"Contract {contractId} not found.");

            var condition = BuildCondition(request.IsAlwaysTrue, request.PerformanceData);
            contract.AddExitClause(request.Name, request.InvokedBy, condition, request.NoticePeriodMonths);
            await _contractRepository.UpdateAsync(gameId, contract, ct).ConfigureAwait(false);
        }

        public async Task AddBonusClauseAsync(Guid gameId, Guid contractId, AddBonusClauseToContractRequest request, CancellationToken ct = default)
        {
            var contract = await _contractRepository.GetByIdAsync(gameId, contractId, ct).ConfigureAwait(false)
                ?? throw new InvalidOperationException($"Contract {contractId} not found.");

            var condition = BuildCondition(request.IsAlwaysTrue, request.PerformanceData);
            contract.AddBonusClause(request.Name, request.InvokedBy, condition, request.Amount);
            await _contractRepository.UpdateAsync(gameId, contract, ct).ConfigureAwait(false);
        }

        public async Task InvokeExitClauseAsync(Guid gameId, Guid contractId, Guid exitClauseId, CancellationToken ct = default)
        {
            var contract = await _contractRepository.GetByIdAsync(gameId, contractId, ct).ConfigureAwait(false)
                ?? throw new InvalidOperationException($"Contract {contractId} not found.");

            if (!contract.ExitClauses.Any(c => c.Id == exitClauseId))
                throw new InvalidOperationException($"Exit clause {exitClauseId} not found on contract {contractId}.");

            await _financeService.RemoveContractSalaryObligationAsync(gameId, contract, ct).ConfigureAwait(false);
            await _contractRepository.DeleteAsync(gameId, contractId, ct).ConfigureAwait(false);
        }

        public async Task CreateContractAsync(Guid gameId, Application.Contracts.CreateContractRequest request, CancellationToken ct = default)
        {
            await _financeService
                .EnsureCanCommitAsync(gameId, request.SalaryPerYear / 12m, $"signing {request.PersonName}", ct)
                .ConfigureAwait(false);

            var contract = new Contract(
                request.TeamId,
                request.TeamName,
                request.PersonPageId,
                request.PersonName,
                request.Role,
                request.StartDate,
                request.EndDate,
                request.SalaryPerYear);
            await _contractRepository.AddAsync(gameId, contract, ct).ConfigureAwait(false);
            await _financeService.SyncContractSalaryObligationAsync(gameId, contract, ct).ConfigureAwait(false);
        }

        private static ContractSummaryVm ToSummaryVm(Contract contract, DateOnly today)
        {
            var days = contract.EndDate.DayNumber - today.DayNumber;
            var hasEmployeeExitClause = contract.ExitClauses.Any(c =>
                c.InvokedBy == ClauseParty.Employee && c.Condition is AlwaysTrueCondition);
            var risk = (days <= 30 || hasEmployeeExitClause) ? ContractRisk.High
                : days <= 90 ? ContractRisk.Medium
                : days <= 180 ? ContractRisk.Low
                : ContractRisk.None;

            return new ContractSummaryVm(
                contract.Id,
                contract.PersonName,
                contract.Role,
                contract.EndDate,
                days,
                contract.SalaryPerYear,
                contract.ExitClauses.Count,
                contract.BonusClauses.Count,
                contract.ExtensionClause is not null,
                risk);
        }

        private static ExitClauseVm MapExitClause(ExitClause c) =>
            new(c.Id,
                c.Name,
                c.InvokedBy == ClauseParty.Team ? "Team" : "Employee",
                c.NoticePeriodMonths,
                ConditionFormatter.Format(c.Condition));

        private static BonusClauseVm MapBonusClause(BonusClause c) =>
            new(c.Id,
                c.Name,
                c.InvokedBy == ClauseParty.Team ? "Team" : "Employee",
                c.Amount,
                FormatAmount(c.Amount),
                ConditionFormatter.Format(c.Condition));

        private static ExtensionClauseVm MapExtensionClause(ExtensionClause c) =>
            new(c.Id,
                c.Name,
                c.InvokedBy == ClauseParty.Team ? "Team" : "Employee",
                c.ExtendedEndDate,
                c.OptionType == OptionType.Unilateral ? "Unilateral" : "Mutual",
                ConditionFormatter.Format(c.Condition));

        private static string FormatAmount(decimal amount)
        {
            if (amount >= 1_000_000) return $"${amount / 1_000_000:F1}M";
            if (amount >= 1_000) return $"${amount / 1_000:F0}K";
            return $"${amount:F0}";
        }

        private static Condition BuildCondition(bool isAlwaysTrue, PerformanceConditionData? data)
        {
            if (isAlwaysTrue || data is null)
                return new AlwaysTrueCondition();

            return new PerformanceCondition(
                data.Metric,
                data.SessionType,
                data.AggregationType,
                data.Operator,
                data.TargetValue,
                data.TimeScope,
                data.LastNWeekends);
        }
    }
}
