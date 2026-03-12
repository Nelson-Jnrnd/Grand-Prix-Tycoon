using GrandPrixTycoon.Application.Contracts;
using GrandPrixTycoon.Application.Entries;
using GrandPrixTycoon.Application.Finance;
using GrandPrixTycoon.Application.Game.Rules;
using GrandPrixTycoon.Domain.Game;
using GrandPrixTycoon.Domain.Management.Finance;

namespace GrandPrixTycoon.Application.Game.Finance;

public sealed class FinanceSeedService : IFinanceSeedService
{
    private readonly IFinanceRepository _financeRepository;
    private readonly ISeasonEntryCatalog _seasonEntryCatalog;
    private readonly IContractRepository _contractRepository;
    private readonly ISeriesSlugResolver _slugResolver;

    public FinanceSeedService(
        IFinanceRepository financeRepository,
        ISeasonEntryCatalog seasonEntryCatalog,
        IContractRepository contractRepository,
        ISeriesSlugResolver slugResolver)
    {
        _financeRepository = financeRepository ?? throw new ArgumentNullException(nameof(financeRepository));
        _seasonEntryCatalog = seasonEntryCatalog ?? throw new ArgumentNullException(nameof(seasonEntryCatalog));
        _contractRepository = contractRepository ?? throw new ArgumentNullException(nameof(contractRepository));
        _slugResolver = slugResolver ?? throw new ArgumentNullException(nameof(slugResolver));
    }

    public async Task SeedIfEmptyAsync(GameSession session, CancellationToken ct = default)
    {
        var existing = await _financeRepository.GetAllStatesAsync(session.Id, ct).ConfigureAwait(false);
        if (existing.Count > 0) return;

        var slug = await _slugResolver.ResolveSlugAsync(session.SeriesId, ct).ConfigureAwait(false);
        var profile = SeriesEconomyProfiles.GetProfile(slug);

        var entries = await _seasonEntryCatalog.GetBySeasonIdAsync(session.CurrentSeasonId, ct).ConfigureAwait(false);
        var teamsWithIds = entries
            .Where(e => e.TeamId.HasValue && !string.IsNullOrWhiteSpace(e.TeamName))
            .DistinctBy(e => e.TeamId)
            .ToList();

        var totalTeams = teamsWithIds.Count;

        for (int i = 0; i < totalTeams; i++)
        {
            var entry = teamsWithIds[i];
            var teamId = entry.TeamId!.Value;
            var tier = ClassifyTier(i, totalTeams);
            var budget = profile.GetBudget(tier);
            var sponsorMonthly = profile.GetSponsorMonthly(tier);

            // Create initial finance state
            var initialMonthKey = session.CurrentDate.Year * 100 + session.CurrentDate.Month;
            var state = new TeamFinanceState(teamId, budget, budget, initialMonthKey);
            await _financeRepository.UpsertStateAsync(session.Id, state, ct).ConfigureAwait(false);

            // Recurring obligation: sponsor income
            await _financeRepository.AddObligationAsync(session.Id,
                new RecurringObligation(
                    Guid.NewGuid(), teamId, "Sponsor Income",
                    sponsorMonthly, TransactionCategory.SponsorIncome,
                    session.CurrentDate),
                ct).ConfigureAwait(false);

            // Recurring obligation: operating costs
            await _financeRepository.AddObligationAsync(session.Id,
                new RecurringObligation(
                    Guid.NewGuid(), teamId, "Operating Costs",
                    -profile.MonthlyOperatingCost, TransactionCategory.OperatingCost,
                    session.CurrentDate),
                ct).ConfigureAwait(false);

            // Recurring obligation: driver salaries from contracts
            var contracts = await _contractRepository.GetByTeamIdAsync(session.Id, teamId, ct).ConfigureAwait(false);
            foreach (var contract in contracts.Where(c => c.Role.Contains("Driver", StringComparison.OrdinalIgnoreCase)))
            {
                await _financeRepository.AddObligationAsync(session.Id,
                    new RecurringObligation(
                        Guid.NewGuid(),
                        teamId,
                        $"Driver Salary - {contract.PersonName}",
                        -(contract.SalaryPerYear / 12m),
                        TransactionCategory.DriverSalary,
                        contract.StartDate,
                        contract.EndDate,
                        FinanceService.BuildContractSalaryReference(contract.Id)),
                    ct).ConfigureAwait(false);
            }
        }
    }

    private static TeamFinancialTier ClassifyTier(int positionIndex, int totalTeams)
    {
        if (totalTeams <= 0) return TeamFinancialTier.Midfield;
        var percent = (double)positionIndex / totalTeams;
        return percent switch
        {
            < 0.3 => TeamFinancialTier.TopTeam,
            < 0.7 => TeamFinancialTier.Midfield,
            _ => TeamFinancialTier.Backmarker
        };
    }
}
