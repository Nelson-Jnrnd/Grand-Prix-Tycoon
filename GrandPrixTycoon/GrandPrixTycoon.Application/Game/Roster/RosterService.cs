using GrandPrixTycoon.Application.Contracts;
using GrandPrixTycoon.Application.Game.Contracts;
using GrandPrixTycoon.Domain.Management.Contracts;

namespace GrandPrixTycoon.Application.Game.Roster
{
    public sealed class RosterService : IRosterService
    {
        private readonly IGameSessionService _sessionService;
        private readonly IContractRepository _contractRepository;

        public RosterService(IGameSessionService sessionService, IContractRepository contractRepository)
        {
            _sessionService = sessionService ?? throw new ArgumentNullException(nameof(sessionService));
            _contractRepository = contractRepository ?? throw new ArgumentNullException(nameof(contractRepository));
        }

        public async Task<RosterViewModel> GetTeamRosterAsync(Guid gameId, CancellationToken ct = default)
        {
            var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
                ?? throw new InvalidOperationException($"Game session {gameId} not found.");

            var contracts = await _contractRepository.GetByTeamIdAsync(gameId, session.TeamId, ct).ConfigureAwait(false);
            var today = session.CurrentDate;

            var drivers = new List<RosterPersonVm>();
            var keyStaff = new List<RosterPersonVm>();

            foreach (var contract in contracts)
            {
                var days = (contract.EndDate.DayNumber - today.DayNumber);
                var risk = ComputeRisk(days, contract);
                var vm = new RosterPersonVm(
                    contract.Id,
                    contract.PersonPageId,
                    contract.PersonName,
                    contract.Role,
                    contract.EndDate,
                    days,
                    FormatSalary(contract.SalaryPerYear),
                    contract.ExitClauses.Count,
                    contract.BonusClauses.Count,
                    contract.ExtensionClause is not null,
                    risk);

                if (IsDriver(contract.Role))
                    drivers.Add(vm);
                else
                    keyStaff.Add(vm);
            }

            drivers = drivers.OrderBy(d => d.DaysUntilExpiry).ToList();
            keyStaff = keyStaff.OrderBy(s => s.DaysUntilExpiry).ToList();
            var riskCount = drivers.Concat(keyStaff).Count(p => p.Risk >= ContractRisk.Medium);

            return new RosterViewModel(drivers, keyStaff, riskCount);
        }

        private static bool IsDriver(string role) =>
            role.Contains("Driver", StringComparison.OrdinalIgnoreCase);

        private static string FormatSalary(decimal amount)
        {
            if (amount >= 1_000_000)
                return $"${amount / 1_000_000:F1}M / yr";
            if (amount >= 1_000)
                return $"${amount / 1_000:F0}K / yr";
            return $"${amount:F0} / yr";
        }

        private static ContractRisk ComputeRisk(int daysUntilExpiry, Contract contract)
        {
            var hasEmployeeExitClause = contract.ExitClauses
                .Any(c => c.InvokedBy == ClauseParty.Employee && c.Condition is AlwaysTrueCondition);

            if (daysUntilExpiry <= 30 || hasEmployeeExitClause)
                return ContractRisk.High;
            if (daysUntilExpiry <= 90)
                return ContractRisk.Medium;
            if (daysUntilExpiry <= 180)
                return ContractRisk.Low;
            return ContractRisk.None;
        }
    }
}
