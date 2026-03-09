using GrandPrixTycoon.Application.Contracts;
using GrandPrixTycoon.Application.Finance;
using GrandPrixTycoon.Application.Game.Contracts;
using GrandPrixTycoon.Application.Game.Rules;
using GrandPrixTycoon.Domain.Management.Contracts;
using GrandPrixTycoon.Domain.Management.Finance;
using GrandPrixTycoon.Domain.Management.Personnel;

namespace GrandPrixTycoon.Application.Game.Staff;

public sealed class StaffService : IStaffService
{
    private readonly IStaffRepository _staffRepository;
    private readonly IContractRepository _contractRepository;
    private readonly IFinanceRepository _financeRepository;
    private readonly IGameSessionService _sessionService;
    private readonly ISeriesSlugResolver _slugResolver;

    public StaffService(
        IStaffRepository staffRepository,
        IContractRepository contractRepository,
        IFinanceRepository financeRepository,
        IGameSessionService sessionService,
        ISeriesSlugResolver slugResolver)
    {
        _staffRepository = staffRepository ?? throw new ArgumentNullException(nameof(staffRepository));
        _contractRepository = contractRepository ?? throw new ArgumentNullException(nameof(contractRepository));
        _financeRepository = financeRepository ?? throw new ArgumentNullException(nameof(financeRepository));
        _sessionService = sessionService ?? throw new ArgumentNullException(nameof(sessionService));
        _slugResolver = slugResolver ?? throw new ArgumentNullException(nameof(slugResolver));
    }

    public async Task<StaffOverviewViewModel> GetStaffOverviewAsync(Guid gameId, CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var slug = await _slugResolver.ResolveSlugAsync(session.SeriesId, ct).ConfigureAwait(false);
        var structure = StaffStructureProfiles.GetStructure(slug);
        var allRequiredRoles = structure.RequiredRoles.Concat(structure.OptionalRoles).ToList();

        var staff = await _staffRepository.GetByTeamIdAsync(gameId, session.TeamId, ct).ConfigureAwait(false);
        var contracts = await _contractRepository.GetByTeamIdAsync(gameId, session.TeamId, ct).ConfigureAwait(false);
        var today = session.CurrentDate;

        var staffContractMap = new Dictionary<string, Contract>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in contracts)
        {
            if (!c.Role.Contains("Driver", StringComparison.OrdinalIgnoreCase))
                staffContractMap.TryAdd(c.PersonName, c);
        }

        var filledSlots = new List<StaffSlotVm>();
        var filledRoles = new HashSet<StaffRole>();

        foreach (var member in staff)
        {
            filledRoles.Add(member.Role);
            staffContractMap.TryGetValue(member.FullName, out var contract);
            var days = contract is not null ? contract.EndDate.DayNumber - today.DayNumber : (int?)null;
            var risk = contract is not null ? ComputeRisk(days!.Value, contract) : ContractRisk.None;

            filledSlots.Add(new StaffSlotVm(
                member.Id,
                member.FullName,
                StaffRoleDisplay.ToDisplayString(member.Role),
                member.Role,
                member.Skills.OverallRating,
                contract?.Id,
                days,
                contract is not null ? FormatSalary(contract.SalaryPerYear) : null,
                risk));
        }

        var vacantRoles = allRequiredRoles.Where(r => !filledRoles.Contains(r)).ToList();

        var obligations = await _financeRepository.GetActiveObligationsAsync(gameId, session.TeamId, ct).ConfigureAwait(false);
        var totalMonthlyCost = obligations
            .Where(o => o.Category == TransactionCategory.StaffSalary)
            .Sum(o => Math.Abs(o.MonthlyAmount));

        return new StaffOverviewViewModel(filledSlots, vacantRoles, FormatSalary(totalMonthlyCost * 12));
    }

    public async Task<StaffDetailViewModel?> GetStaffDetailAsync(Guid gameId, Guid staffId, CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var member = await _staffRepository.GetByIdAsync(gameId, staffId, ct).ConfigureAwait(false);
        if (member is null) return null;

        var contracts = await _contractRepository.GetByTeamIdAsync(gameId, session.TeamId, ct).ConfigureAwait(false);
        var contract = contracts.FirstOrDefault(c =>
            c.PersonName.Equals(member.FullName, StringComparison.OrdinalIgnoreCase) &&
            !c.Role.Contains("Driver", StringComparison.OrdinalIgnoreCase));

        var today = session.CurrentDate;
        var days = contract is not null ? contract.EndDate.DayNumber - today.DayNumber : (int?)null;
        var risk = contract is not null ? ComputeRisk(days!.Value, contract) : ContractRisk.None;
        var age = today.Year - member.DateOfBirth.Year -
            (today.DayOfYear < member.DateOfBirth.DayOfYear ? 1 : 0);

        var coreSkills = member.Skills.CoreSkills.ToDictionary(
            kv => kv.Key.ToString(), kv => kv.Value);
        var domainSkills = member.Skills.DomainSkills.ToDictionary(
            kv => kv.Key.ToString(), kv => kv.Value);

        return new StaffDetailViewModel(
            member.Id,
            member.FirstName,
            member.LastName,
            StaffRoleDisplay.ToDisplayString(member.Role),
            member.Role,
            age,
            member.Nationality.Value,
            member.Skills.OverallRating,
            coreSkills,
            domainSkills,
            contract?.Id,
            days,
            contract is not null ? FormatSalary(contract.SalaryPerYear) : null,
            risk);
    }

    public async Task<IReadOnlyList<StaffCandidateVm>> GetCandidatesAsync(
        Guid gameId, StaffRole? roleFilter = null, CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var slug = await _slugResolver.ResolveSlugAsync(session.SeriesId, ct).ConfigureAwait(false);
        var freeAgents = await _staffRepository.GetUnassignedAsync(gameId, ct).ConfigureAwait(false);
        var today = session.CurrentDate;

        var candidates = freeAgents
            .Where(s => roleFilter is null || s.Role == roleFilter)
            .Select(s =>
            {
                var age = today.Year - s.DateOfBirth.Year -
                    (today.DayOfYear < s.DateOfBirth.DayOfYear ? 1 : 0);
                var salary = StaffSalaryProfiles.GetAnnualSalary(slug, s.Role, TeamFinancialTier.Midfield);
                return new StaffCandidateVm(
                    s.Id,
                    s.FullName,
                    StaffRoleDisplay.ToDisplayString(s.Role),
                    s.Role,
                    s.Skills.OverallRating,
                    age,
                    s.Nationality.Value,
                    salary,
                    FormatSalary(salary));
            })
            .OrderByDescending(c => c.OverallRating)
            .ToList();

        return candidates;
    }

    public async Task HireStaffAsync(Guid gameId, HireStaffRequest request, CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var staff = await _staffRepository.GetByIdAsync(gameId, request.StaffId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Staff member {request.StaffId} not found.");

        // Move from free-agent pool to player's team
        await _staffRepository.UpdateTeamIdAsync(gameId, staff.Id, session.TeamId, ct).ConfigureAwait(false);

        // Create contract
        var roleDisplay = StaffRoleDisplay.ToDisplayString(staff.Role);
        var contract = new Contract(
            session.TeamId, session.TeamName,
            personPageId: null,
            staff.FullName,
            roleDisplay,
            session.CurrentDate,
            session.CurrentDate.AddYears(request.DurationYears),
            request.AnnualSalary);

        await _contractRepository.AddAsync(gameId, contract, ct).ConfigureAwait(false);

        // Create recurring salary obligation
        var obligation = new RecurringObligation(
            Guid.NewGuid(), session.TeamId,
            $"{roleDisplay} Salary",
            -(request.AnnualSalary / 12m),
            TransactionCategory.StaffSalary,
            session.CurrentDate,
            session.CurrentDate.AddYears(request.DurationYears));

        await _financeRepository.AddObligationAsync(gameId, obligation, ct).ConfigureAwait(false);
    }

    public async Task ReplaceStaffAsync(Guid gameId, ReplaceStaffRequest request, CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        // Get old staff info
        var oldStaff = await _staffRepository.GetByIdAsync(gameId, request.CurrentStaffId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Current staff {request.CurrentStaffId} not found.");

        // Find and remove old staff contract
        var contracts = await _contractRepository.GetByTeamIdAsync(gameId, session.TeamId, ct).ConfigureAwait(false);
        var oldContract = contracts.FirstOrDefault(c =>
            c.PersonName.Equals(oldStaff.FullName, StringComparison.OrdinalIgnoreCase) &&
            !c.Role.Contains("Driver", StringComparison.OrdinalIgnoreCase));

        if (oldContract is not null)
            await _contractRepository.DeleteAsync(gameId, oldContract.Id, ct).ConfigureAwait(false);

        // Deactivate old salary obligation
        var obligations = await _financeRepository.GetActiveObligationsAsync(gameId, session.TeamId, ct).ConfigureAwait(false);
        var oldObligation = obligations.FirstOrDefault(o =>
            o.Category == TransactionCategory.StaffSalary &&
            o.Name.Contains(StaffRoleDisplay.ToDisplayString(oldStaff.Role), StringComparison.OrdinalIgnoreCase));

        if (oldObligation is not null)
        {
            oldObligation.Deactivate();
            await _financeRepository.UpdateObligationAsync(gameId, oldObligation, ct).ConfigureAwait(false);
        }

        // Move old staff to free-agent pool
        await _staffRepository.UpdateTeamIdAsync(gameId, oldStaff.Id, 0, ct).ConfigureAwait(false);

        // Hire new staff
        await HireStaffAsync(gameId, new HireStaffRequest(
            request.NewStaffId, request.DurationYears, request.AnnualSalary), ct).ConfigureAwait(false);
    }

    private static ContractRisk ComputeRisk(int daysUntilExpiry, Contract contract)
    {
        var hasEmployeeExitClause = contract.ExitClauses
            .Any(c => c.InvokedBy == ClauseParty.Employee && c.Condition is AlwaysTrueCondition);

        if (daysUntilExpiry <= 30 || hasEmployeeExitClause) return ContractRisk.High;
        if (daysUntilExpiry <= 90) return ContractRisk.Medium;
        if (daysUntilExpiry <= 180) return ContractRisk.Low;
        return ContractRisk.None;
    }

    private static string FormatSalary(decimal amount)
    {
        if (amount >= 1_000_000) return $"${amount / 1_000_000:F1}M / yr";
        if (amount >= 1_000) return $"${amount / 1_000:F0}K / yr";
        return $"${amount:F0} / yr";
    }
}
