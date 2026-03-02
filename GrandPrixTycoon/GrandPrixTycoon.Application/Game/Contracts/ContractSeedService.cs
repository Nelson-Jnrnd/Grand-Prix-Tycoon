using GrandPrixTycoon.Application.Contracts;
using GrandPrixTycoon.Application.Entries;
using GrandPrixTycoon.Domain.Game;
using GrandPrixTycoon.Domain.Management.Contracts;

namespace GrandPrixTycoon.Application.Game.Contracts
{
    public sealed class ContractSeedService : IContractSeedService
    {
        private readonly IContractRepository _contractRepository;
        private readonly ISeasonEntryCatalog _seasonEntryCatalog;
        private readonly IDriverAssignmentCatalog _driverAssignmentCatalog;

        public ContractSeedService(
            IContractRepository contractRepository,
            ISeasonEntryCatalog seasonEntryCatalog,
            IDriverAssignmentCatalog driverAssignmentCatalog)
        {
            _contractRepository = contractRepository;
            _seasonEntryCatalog = seasonEntryCatalog;
            _driverAssignmentCatalog = driverAssignmentCatalog;
        }

        public async Task SeedIfEmptyAsync(GameSession session, CancellationToken ct = default)
        {
            var existing = await _contractRepository.GetAllAsync(session.Id, ct).ConfigureAwait(false);
            if (existing.Count > 0) return;

            var entries = await _seasonEntryCatalog
                .GetBySeasonIdAsync(session.CurrentSeasonId, ct)
                .ConfigureAwait(false);

            var startDate = session.CurrentDate;
            var endDate = startDate.AddYears(2);

            foreach (var entry in entries)
            {
                if (entry.TeamId is null || string.IsNullOrWhiteSpace(entry.TeamName))
                    continue;

                var assignments = await _driverAssignmentCatalog
                    .GetByEntryIdAsync(entry.Id, ct)
                    .ConfigureAwait(false);

                foreach (var assignment in assignments)
                {
                    if (string.IsNullOrWhiteSpace(assignment.DriverName))
                        continue;

                    var contract = new Contract(
                        entry.TeamId.Value,
                        entry.TeamName,
                        assignment.PageId,
                        assignment.DriverName,
                        "Driver",
                        startDate,
                        endDate,
                        1_000_000m);

                    await _contractRepository.AddAsync(session.Id, contract, ct).ConfigureAwait(false);
                }
            }
        }
    }
}
