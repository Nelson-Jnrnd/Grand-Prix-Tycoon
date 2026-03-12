using GrandPrixTycoon.Application.Contracts;
using GrandPrixTycoon.Application.Entries;
using GrandPrixTycoon.Application.Finance;
using GrandPrixTycoon.Application.Game.Finance;
using GrandPrixTycoon.Application.Game.Rules;
using GrandPrixTycoon.Domain.Game;
using GrandPrixTycoon.Domain.Management.Contracts;
using GrandPrixTycoon.Domain.Management.Countries;
using GrandPrixTycoon.Domain.Management.Finance;
using GrandPrixTycoon.Domain.Management.Personnel;

namespace GrandPrixTycoon.Application.Game.Staff;

public sealed class StaffSeedService : IStaffSeedService
{
    private readonly IStaffRepository _staffRepository;
    private readonly IContractRepository _contractRepository;
    private readonly IFinanceRepository _financeRepository;
    private readonly ISeasonEntryCatalog _seasonEntryCatalog;
    private readonly ISeriesSlugResolver _slugResolver;

    private readonly StaffNameGenerator _nameGenerator = new();
    private readonly StaffSkillGenerator _skillGenerator = new();

    public StaffSeedService(
        IStaffRepository staffRepository,
        IContractRepository contractRepository,
        IFinanceRepository financeRepository,
        ISeasonEntryCatalog seasonEntryCatalog,
        ISeriesSlugResolver slugResolver)
    {
        _staffRepository = staffRepository ?? throw new ArgumentNullException(nameof(staffRepository));
        _contractRepository = contractRepository ?? throw new ArgumentNullException(nameof(contractRepository));
        _financeRepository = financeRepository ?? throw new ArgumentNullException(nameof(financeRepository));
        _seasonEntryCatalog = seasonEntryCatalog ?? throw new ArgumentNullException(nameof(seasonEntryCatalog));
        _slugResolver = slugResolver ?? throw new ArgumentNullException(nameof(slugResolver));
    }

    public async Task SeedIfEmptyAsync(GameSession session, CancellationToken ct = default)
    {
        var existing = await _staffRepository.GetAllAsync(session.Id, ct).ConfigureAwait(false);
        if (existing.Count > 0) return;

        var slug = await _slugResolver.ResolveSlugAsync(session.SeriesId, ct).ConfigureAwait(false);
        var structure = StaffStructureProfiles.GetStructure(slug);

        var entries = await _seasonEntryCatalog.GetBySeasonIdAsync(session.CurrentSeasonId, ct).ConfigureAwait(false);
        var teamsWithIds = entries
            .Where(e => e.TeamId.HasValue && !string.IsNullOrWhiteSpace(e.TeamName))
            .DistinctBy(e => e.TeamId)
            .ToList();

        var rng = new Random(session.Id.GetHashCode());
        var totalTeams = teamsWithIds.Count;

        for (int i = 0; i < totalTeams; i++)
        {
            var entry = teamsWithIds[i];
            var teamId = entry.TeamId!.Value;
            var tier = ClassifyTier(i, totalTeams);

            foreach (var role in structure.RequiredRoles)
            {
                await CreateStaffForTeamAsync(
                    session, teamId, entry.TeamName!, role, tier, slug, rng, ct).ConfigureAwait(false);
            }
        }

        // Generate free-agent pool
        var allRoles = structure.RequiredRoles.Concat(structure.OptionalRoles).Distinct().ToList();
        var freeAgentCount = Math.Max(10, totalTeams);
        for (int j = 0; j < freeAgentCount; j++)
        {
            var role = allRoles[rng.Next(allRoles.Count)];
            var staff = GenerateStaffMember(role, TeamFinancialTier.Midfield, rng, session.CurrentDate);
            await _staffRepository.AddAsync(session.Id, 0, staff, ct).ConfigureAwait(false);
        }
    }

    private async Task CreateStaffForTeamAsync(
        GameSession session, int teamId, string teamName,
        StaffRole role, TeamFinancialTier tier, string? slug,
        Random rng, CancellationToken ct)
    {
        var staff = GenerateStaffMember(role, tier, rng, session.CurrentDate);
        await _staffRepository.AddAsync(session.Id, teamId, staff, ct).ConfigureAwait(false);

        var salary = StaffSalaryProfiles.GetAnnualSalary(slug, role, tier);
        var roleDisplay = StaffRoleDisplay.ToDisplayString(role);

        var contract = new Contract(
            teamId, teamName,
            personPageId: null,
            staff.FullName,
            roleDisplay,
            session.CurrentDate,
            session.CurrentDate.AddYears(2),
            salary);

        await _contractRepository.AddAsync(session.Id, contract, ct).ConfigureAwait(false);

        var monthlySalary = salary / 12m;
        var obligation = new RecurringObligation(
            Guid.NewGuid(),
            teamId,
            $"{roleDisplay} Salary - {staff.FullName}",
            -monthlySalary,
            TransactionCategory.StaffSalary,
            contract.StartDate,
            contract.EndDate,
            FinanceService.BuildContractSalaryReference(contract.Id));

        await _financeRepository.AddObligationAsync(session.Id, obligation, ct).ConfigureAwait(false);
    }

    private StaffMember GenerateStaffMember(
        StaffRole role, TeamFinancialTier tier, Random rng, DateOnly currentDate)
    {
        var (firstName, lastName, nationality, gender) = _nameGenerator.Generate(rng);
        var skills = _skillGenerator.Generate(role, tier, rng);
        var age = rng.Next(35, 62);
        var dob = currentDate.AddYears(-age).AddDays(-rng.Next(365));

        return new StaffMember(
            Guid.NewGuid(),
            firstName, lastName,
            dob, nationality, gender,
            role, skills);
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
