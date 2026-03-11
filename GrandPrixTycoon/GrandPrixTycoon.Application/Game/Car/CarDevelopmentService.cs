using GrandPrixTycoon.Application.Game.Finance;
using GrandPrixTycoon.Application.Game.Rules;
using GrandPrixTycoon.Application.Game.Staff;
using GrandPrixTycoon.Domain.Management.Car;
using GrandPrixTycoon.Domain.Management.Finance;
using GrandPrixTycoon.Domain.Management.Personnel;

namespace GrandPrixTycoon.Application.Game.Car;

public sealed class CarDevelopmentService : ICarDevelopmentService
{
    private readonly ICarRepository _carRepository;
    private readonly IStaffRepository _staffRepository;
    private readonly IGameSessionService _sessionService;
    private readonly IFinanceService _financeService;
    private readonly ISeriesSlugResolver _slugResolver;

    public CarDevelopmentService(
        ICarRepository carRepository,
        IStaffRepository staffRepository,
        IGameSessionService sessionService,
        IFinanceService financeService,
        ISeriesSlugResolver slugResolver)
    {
        _carRepository = carRepository ?? throw new ArgumentNullException(nameof(carRepository));
        _staffRepository = staffRepository ?? throw new ArgumentNullException(nameof(staffRepository));
        _sessionService = sessionService ?? throw new ArgumentNullException(nameof(sessionService));
        _financeService = financeService ?? throw new ArgumentNullException(nameof(financeService));
        _slugResolver = slugResolver ?? throw new ArgumentNullException(nameof(slugResolver));
    }

    // ── GetCarOverviewAsync ────────────────────────────────────────────────────

    public async Task<CarOverviewVm> GetCarOverviewAsync(Guid gameId, CancellationToken ct = default)
    {
        var session = await GetSessionAsync(gameId, ct);
        var parts = await _carRepository.GetPartsForTeamAsync(gameId, session.TeamId, ct)
            .ConfigureAwait(false);

        var snapshot = CarPerformanceCalculator.Calculate(session.TeamId, parts);

        var attributes = snapshot.Attributes
            .Select(kv => new CarAttributeVm(
                FormatAttributeName(kv.Key),
                kv.Key,
                kv.Value,
                GetAttributeGroup(kv.Key)))
            .OrderBy(a => a.GroupLabel)
            .ThenBy(a => a.Attribute)
            .ToList();

        var partVms = parts
            .OrderBy(p => p.Category)
            .Select(p => new PartSummaryVm(
                p.Id,
                p.Name,
                CarSeedService.FormatCategoryName(p.Category),
                p.Category,
                p.Version,
                p.OverallContribution,
                p.ReliabilityRating,
                p.IntroducedDate.ToString("MMM yyyy")))
            .ToList();

        return new CarOverviewVm(snapshot.OverallRating, snapshot.ReliabilityRating, attributes, partVms);
    }

    // ── GetDevelopmentPageAsync ────────────────────────────────────────────────

    public async Task<DevelopmentPageVm> GetDevelopmentPageAsync(
        Guid gameId, CancellationToken ct = default)
    {
        var session = await GetSessionAsync(gameId, ct);
        var slug = await _slugResolver.ResolveSlugAsync(session.SeriesId, ct).ConfigureAwait(false);
        var profile = SeriesDevelopmentProfiles.GetProfile(slug);

        var activeProjects = await _carRepository
            .GetProjectsForTeamAsync(gameId, session.TeamId, ProjectStatus.Active, ct)
            .ConfigureAwait(false);

        var completedProjects = await _carRepository
            .GetProjectsForTeamAsync(gameId, session.TeamId, ProjectStatus.Completed, ct)
            .ConfigureAwait(false);

        var failedProjects = await _carRepository
            .GetProjectsForTeamAsync(gameId, session.TeamId, ProjectStatus.Failed, ct)
            .ConfigureAwait(false);

        var usedCapacity = activeProjects.Sum(p => p.CapacityCost);
        var totalCapacity = await ComputeTotalCapacityAsync(gameId, session.TeamId, profile, ct);
        var availableCapacity = Math.Max(0, totalCapacity - usedCapacity);

        var activeVms = activeProjects
            .Select(p => new ActiveProjectVm(
                p.Id,
                p.Name,
                FormatAreaName(p.Area),
                p.TargetPartCategory.HasValue ? CarSeedService.FormatCategoryName(p.TargetPartCategory.Value) : null,
                p.ProgressPercent(session.CurrentDate),
                p.ExpectedCompletionDate.ToString("MMM d, yyyy"),
                FormatCurrency(-p.EstimatedCost),
                p.CapacityCost))
            .ToList();

        var historyVms = completedProjects
            .Concat(failedProjects)
            .OrderByDescending(p => p.ActualCompletionDate)
            .Take(20)
            .Select(p => new CompletedProjectVm(
                p.Id,
                p.Name,
                FormatAreaName(p.Area),
                p.Status.ToString(),
                p.ActualGain is > 0 ? $"+{p.ActualGain}" : null,
                p.ActualCompletionDate?.ToString("MMM d, yyyy") ?? "",
                FormatCurrency(-p.ActualCostSoFar),
                ComputeOutcomeLabel(p)))
            .ToList();

        var launchOptions = BuildLaunchOptions(profile, slug);

        return new DevelopmentPageVm(
            totalCapacity, usedCapacity, availableCapacity,
            profile.IsSpecSeries,
            profile.MaxParallelProjects,
            Math.Max(0, totalCapacity - profile.BaseCapacity),
            activeVms, historyVms, launchOptions);
    }

    // ── LaunchProjectAsync ─────────────────────────────────────────────────────

    public async Task<Guid> LaunchProjectAsync(
        Guid gameId, LaunchProjectRequest request, CancellationToken ct = default)
    {
        var session = await GetSessionAsync(gameId, ct);
        var slug = await _slugResolver.ResolveSlugAsync(session.SeriesId, ct).ConfigureAwait(false);
        var profile = SeriesDevelopmentProfiles.GetProfile(slug);

        if (!profile.AllowedAreas.Contains(request.Area))
            throw new InvalidOperationException(
                $"Development area {request.Area} is not permitted in this series.");

        if (request.TargetPartCategory.HasValue &&
            !profile.DevelopableCategories.Contains(request.TargetPartCategory.Value))
            throw new InvalidOperationException(
                $"Part {request.TargetPartCategory} cannot be developed in this series.");

        var activeProjects = await _carRepository
            .GetProjectsForTeamAsync(gameId, session.TeamId, ProjectStatus.Active, ct)
            .ConfigureAwait(false);

        if (activeProjects.Count >= profile.MaxParallelProjects)
            throw new InvalidOperationException(
                $"Maximum of {profile.MaxParallelProjects} parallel projects reached.");

        var capacityCost = request.TargetPartCategory.HasValue ? 2 : 3;
        var usedCapacity = activeProjects.Sum(p => p.CapacityCost);
        var totalCapacity = await ComputeTotalCapacityAsync(gameId, session.TeamId, profile, ct);
        if (usedCapacity + capacityCost > totalCapacity)
            throw new InvalidOperationException("Insufficient development capacity.");

        var estimatedCost = GetBaseProjectCost(slug)
            * profile.ProjectCostMultiplier
            * GetAreaCostMultiplier(request.Area);

        var name = request.CustomName
            ?? $"{FormatAreaName(request.Area)} "
               + (request.TargetPartCategory.HasValue
                   ? CarSeedService.FormatCategoryName(request.TargetPartCategory.Value)
                   : "Program")
               + $" R{activeProjects.Count + 1}";

        var project = new DevelopmentProject(
            Guid.NewGuid(),
            session.TeamId,
            name,
            request.TargetPartCategory,
            request.Area,
            session.CurrentDate,
            session.CurrentDate.AddDays(profile.BaseProjectDurationDays),
            estimatedCost,
            expectedGain: request.TargetPartCategory.HasValue ? 5 : 3,
            capacityCost);

        await _carRepository.AddProjectAsync(gameId, project, ct).ConfigureAwait(false);

        // 30% upfront cost
        var upfront = estimatedCost * 0.3m;
        project.AddCost(upfront);
        await _carRepository.UpdateProjectAsync(gameId, project, ct).ConfigureAwait(false);

        await _financeService.RecordTransactionAsync(
            gameId, session.TeamId, -upfront,
            TransactionCategory.DevelopmentSpending,
            $"R&D: {project.Name} (start)", ct).ConfigureAwait(false);

        return project.Id;
    }

    // ── CancelProjectAsync ─────────────────────────────────────────────────────

    public async Task CancelProjectAsync(Guid gameId, Guid projectId, CancellationToken ct = default)
    {
        var session = await GetSessionAsync(gameId, ct);
        var project = await _carRepository.GetProjectByIdAsync(gameId, projectId, ct)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Project {projectId} not found.");

        if (project.Status != ProjectStatus.Active)
            throw new InvalidOperationException("Project is not active.");

        project.Cancel(session.CurrentDate);
        await _carRepository.UpdateProjectAsync(gameId, project, ct).ConfigureAwait(false);
    }

    // ── ProcessDevelopmentProgressAsync ───────────────────────────────────────

    public async Task ProcessDevelopmentProgressAsync(
        Guid gameId, DateOnly previousDate, DateOnly currentDate, CancellationToken ct = default)
    {
        var allActive = await _carRepository.GetAllActiveProjectsAsync(gameId, ct)
            .ConfigureAwait(false);

        if (allActive.Count == 0) return;

        var rng = new Random(HashCode.Combine(gameId, currentDate.DayNumber));

        foreach (var teamGroup in allActive.GroupBy(p => p.TeamId))
        {
            var teamId = teamGroup.Key;
            var teamStaff = await _staffRepository.GetByTeamIdAsync(gameId, teamId, ct)
                .ConfigureAwait(false);

            var td = teamStaff.FirstOrDefault(s => s.Role == StaffRole.TechnicalDirector);
            var ce = teamStaff.FirstOrDefault(s => s.Role == StaffRole.ChiefEngineer);

            foreach (var project in teamGroup)
            {
                if (!project.IsDue(currentDate)) continue;

                var staffModifier = ComputeStaffModifier(project.Area, td, ce);
                var baseResult = project.ExpectedGain * staffModifier;
                var randomFactor = 0.6 + rng.NextDouble() * 0.4;
                var actualGain = Math.Clamp(
                    (int)Math.Round(baseResult * randomFactor),
                    0,
                    (int)(project.ExpectedGain * 1.3));

                if (actualGain <= 0)
                {
                    project.Fail(currentDate);
                }
                else
                {
                    project.Complete(actualGain, currentDate);

                    if (project.TargetPartCategory.HasValue)
                    {
                        await ApplyUpgradeToPartAsync(
                            gameId, teamId, project.TargetPartCategory.Value,
                            actualGain, project.Id, currentDate, ct).ConfigureAwait(false);
                    }
                    else
                    {
                        // Area-based program: improve the weakest part in the area's scope
                        await ApplyAreaUpgradeAsync(
                            gameId, teamId, project.Area,
                            actualGain, project.Id, currentDate, ct).ConfigureAwait(false);
                    }
                }

                // Remaining 70% cost on completion
                var remaining = project.EstimatedCost * 0.7m;
                project.AddCost(remaining);

                await _carRepository.UpdateProjectAsync(gameId, project, ct).ConfigureAwait(false);

                await _financeService.RecordTransactionAsync(
                    gameId, teamId, -remaining,
                    TransactionCategory.DevelopmentSpending,
                    $"R&D: {project.Name} ({project.Status.ToString().ToLowerInvariant()})",
                    ct).ConfigureAwait(false);
            }
        }
    }

    // ── GetAvailableCapacityAsync ──────────────────────────────────────────────

    public async Task<int> GetAvailableCapacityAsync(Guid gameId, CancellationToken ct = default)
    {
        var session = await GetSessionAsync(gameId, ct);
        var slug = await _slugResolver.ResolveSlugAsync(session.SeriesId, ct).ConfigureAwait(false);
        var profile = SeriesDevelopmentProfiles.GetProfile(slug);

        var total = await ComputeTotalCapacityAsync(gameId, session.TeamId, profile, ct);
        var active = await _carRepository
            .GetProjectsForTeamAsync(gameId, session.TeamId, ProjectStatus.Active, ct)
            .ConfigureAwait(false);

        return Math.Max(0, total - active.Sum(p => p.CapacityCost));
    }

    // ── Private helpers ────────────────────────────────────────────────────────

    private async Task<Domain.Game.GameSession> GetSessionAsync(Guid gameId, CancellationToken ct) =>
        await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
        ?? throw new InvalidOperationException($"Game session {gameId} not found.");

    private async Task<int> ComputeTotalCapacityAsync(
        Guid gameId, int teamId, SeriesDevelopmentProfile profile, CancellationToken ct)
    {
        var staff = await _staffRepository.GetByTeamIdAsync(gameId, teamId, ct).ConfigureAwait(false);
        var td = staff.FirstOrDefault(s => s.Role == StaffRole.TechnicalDirector);
        var ce = staff.FirstOrDefault(s => s.Role == StaffRole.ChiefEngineer);

        var bonus = 0;
        if (td is not null) bonus += td.Skills.OverallRating / 40;
        if (ce is not null) bonus += ce.Skills.OverallRating / 40;

        return profile.BaseCapacity + bonus;
    }

    private static double ComputeStaffModifier(
        DevelopmentArea area, StaffMember? td, StaffMember? ce)
    {
        if (td is null && ce is null) return 0.3;

        var relevantSkills = GetRelevantSkills(area);
        var skillValues = relevantSkills
            .Select(skill => Math.Max(
                td?.Skills.GetDomain(skill) ?? 0,
                ce?.Skills.GetDomain(skill) ?? 0))
            .ToList();

        if (skillValues.Count == 0) return 0.5;

        return Math.Clamp(skillValues.Average() / 80.0, 0.3, 1.5);
    }

    private static DomainSkill[] GetRelevantSkills(DevelopmentArea area) => area switch
    {
        DevelopmentArea.Aerodynamics => [DomainSkill.Aerodynamics, DomainSkill.Simulation],
        DevelopmentArea.Mechanical   => [DomainSkill.VehicleDynamics, DomainSkill.Simulation],
        DevelopmentArea.Powertrain   => [DomainSkill.PowerUnit, DomainSkill.Simulation],
        DevelopmentArea.Reliability  => [DomainSkill.VehicleDynamics, DomainSkill.PowerUnit, DomainSkill.Aerodynamics],
        DevelopmentArea.Setup        => [DomainSkill.VehicleDynamics, DomainSkill.Strategy],
        _                            => [DomainSkill.Simulation]
    };

    private async Task ApplyUpgradeToPartAsync(
        Guid gameId, int teamId, PartCategory category,
        int gainAmount, Guid projectId, DateOnly currentDate, CancellationToken ct)
    {
        var teamParts = await _carRepository
            .GetPartsForTeamAsync(gameId, teamId, ct).ConfigureAwait(false);

        var current = teamParts
            .Where(p => p.Category == category)
            .OrderByDescending(p => p.Version)
            .FirstOrDefault();

        if (current is null) return;

        var newContributions = current.AttributeContributions
            .ToDictionary(kv => kv.Key, kv => Math.Clamp(kv.Value + gainAmount, 1, 99));

        var newReliability = Math.Clamp(current.ReliabilityRating + gainAmount / 2, 1, 99);

        var newPart = new PartSpec(
            Guid.NewGuid(),
            teamId,
            category,
            current.Version + 1,
            $"{CarSeedService.FormatCategoryName(category)} Mk{current.Version + 1}",
            newContributions,
            newReliability,
            currentDate,
            projectId);

        await _carRepository.AddPartAsync(gameId, newPart, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// For area-based programs (no TargetPartCategory): upgrades the weakest part
    /// in the area's relevant categories. This focuses the program's benefit on the
    /// area's bottleneck and keeps a traceable part-version record.
    /// </summary>
    private async Task ApplyAreaUpgradeAsync(
        Guid gameId, int teamId, DevelopmentArea area,
        int gainAmount, Guid projectId, DateOnly currentDate, CancellationToken ct)
    {
        var relevantCategories = GetAreaCategories(area);
        if (relevantCategories.Count == 0) return;

        var teamParts = await _carRepository
            .GetPartsForTeamAsync(gameId, teamId, ct).ConfigureAwait(false);

        var weakest = teamParts
            .Where(p => relevantCategories.Contains(p.Category))
            .OrderBy(p => p.OverallContribution)
            .FirstOrDefault();

        if (weakest is null) return;

        // Area programs are slightly less targeted than part-specific ones
        var areaGain = Math.Max(1, gainAmount - 1);
        await ApplyUpgradeToPartAsync(
            gameId, teamId, weakest.Category,
            areaGain, projectId, currentDate, ct).ConfigureAwait(false);
    }

    private static IReadOnlyList<PartCategory> GetAreaCategories(DevelopmentArea area) => area switch
    {
        DevelopmentArea.Aerodynamics => [PartCategory.FrontWing, PartCategory.RearWing,
                                         PartCategory.Floor, PartCategory.Sidepods],
        DevelopmentArea.Mechanical   => [PartCategory.Suspension, PartCategory.Brakes,
                                         PartCategory.Steering, PartCategory.Chassis],
        DevelopmentArea.Powertrain   => [PartCategory.PowerUnit, PartCategory.Gearbox,
                                         PartCategory.Cooling],
        DevelopmentArea.Reliability  => [PartCategory.Chassis, PartCategory.PowerUnit,
                                         PartCategory.Gearbox, PartCategory.Cooling,
                                         PartCategory.Brakes],
        DevelopmentArea.Setup        => [PartCategory.Suspension, PartCategory.Steering,
                                         PartCategory.Chassis],
        _                            => []
    };

    private static List<LaunchOptionVm> BuildLaunchOptions(SeriesDevelopmentProfile profile, string? slug)
    {
        var options = new List<LaunchOptionVm>();

        // Part-specific upgrades
        foreach (var category in profile.DevelopableCategories)
        {
            var area = MapCategoryToArea(category);
            if (!profile.AllowedAreas.Contains(area)) continue;

            var cost = GetBaseProjectCost(slug) * profile.ProjectCostMultiplier * GetAreaCostMultiplier(area);

            options.Add(new LaunchOptionVm(
                category, area,
                $"{CarSeedService.FormatCategoryName(category)} Upgrade",
                $"Improve the {CarSeedService.FormatCategoryName(category)} ({FormatAreaName(area)} area)",
                profile.BaseProjectDurationDays,
                FormatCurrency(-cost),
                ExpectedGain: 5,
                CapacityCost: 2));
        }

        // General area programs (non-spec only, excluding Reliability/Setup which have dedicated entries)
        if (!profile.IsSpecSeries)
        {
            foreach (var area in profile.AllowedAreas)
            {
                if (area == DevelopmentArea.Reliability || area == DevelopmentArea.Setup) continue;

                var cost = GetBaseProjectCost(slug) * profile.ProjectCostMultiplier
                    * GetAreaCostMultiplier(area) * 1.5m;

                options.Add(new LaunchOptionVm(
                    null, area,
                    $"{FormatAreaName(area)} Program",
                    $"General {FormatAreaName(area).ToLowerInvariant()} development",
                    (int)(profile.BaseProjectDurationDays * 1.2),
                    FormatCurrency(-cost),
                    ExpectedGain: 3,
                    CapacityCost: 3));
            }
        }

        // Reliability and Setup always available if the series allows them
        foreach (var area in new[] { DevelopmentArea.Reliability, DevelopmentArea.Setup })
        {
            if (!profile.AllowedAreas.Contains(area)) continue;

            var cost = GetBaseProjectCost(slug) * profile.ProjectCostMultiplier * GetAreaCostMultiplier(area);

            options.Add(new LaunchOptionVm(
                null, area,
                $"{FormatAreaName(area)} Focus",
                $"Cross-cutting {FormatAreaName(area).ToLowerInvariant()} work",
                (int)(profile.BaseProjectDurationDays * 0.8),
                FormatCurrency(-cost),
                ExpectedGain: 3,
                CapacityCost: 2));
        }

        return options;
    }

    private static DevelopmentArea MapCategoryToArea(PartCategory category) => category switch
    {
        PartCategory.FrontWing or PartCategory.RearWing
            or PartCategory.Floor or PartCategory.Sidepods
            => DevelopmentArea.Aerodynamics,
        PartCategory.PowerUnit or PartCategory.Gearbox or PartCategory.Cooling
            => DevelopmentArea.Powertrain,
        _   => DevelopmentArea.Mechanical
    };

    private static decimal GetAreaCostMultiplier(DevelopmentArea area) => area switch
    {
        DevelopmentArea.Powertrain   => 1.5m,
        DevelopmentArea.Aerodynamics => 1.2m,
        DevelopmentArea.Mechanical   => 0.8m,
        DevelopmentArea.Setup        => 0.5m,
        DevelopmentArea.Reliability  => 0.5m,
        _                            => 1.0m
    };

    private static decimal GetBaseProjectCost(string? slug) => slug switch
    {
        SeriesSlug.F1      => 3_000_000m,
        SeriesSlug.F2      => 300_000m,
        SeriesSlug.F3      => 150_000m,
        SeriesSlug.FormulaE => 800_000m,
        SeriesSlug.IndyCar => 600_000m,
        _                  => 500_000m
    };

    private static string FormatAreaName(DevelopmentArea area) => area switch
    {
        DevelopmentArea.Aerodynamics => "Aero",
        DevelopmentArea.Mechanical   => "Mechanical",
        DevelopmentArea.Powertrain   => "Powertrain",
        DevelopmentArea.Reliability  => "Reliability",
        DevelopmentArea.Setup        => "Setup",
        _                            => area.ToString()
    };

    private static string FormatAttributeName(CarAttribute attr) => attr switch
    {
        CarAttribute.EntryStability       => "Entry Stability",
        CarAttribute.TurnInResponse       => "Turn-In Response",
        CarAttribute.LowSpeedCornering    => "Low-Speed Cornering",
        CarAttribute.MediumSpeedCornering => "Mid-Speed Cornering",
        CarAttribute.HighSpeedCornering   => "High-Speed Cornering",
        CarAttribute.HighSpeedStability   => "High-Speed Stability",
        CarAttribute.Traction             => "Traction",
        CarAttribute.PowerOutput          => "Power Output",
        CarAttribute.DragEfficiency       => "Drag Efficiency",
        CarAttribute.SetupWindow          => "Setup Window",
        CarAttribute.TireManagement       => "Tire Management",
        CarAttribute.Reliability          => "Reliability",
        CarAttribute.EnergyDeployment     => "Energy Deployment",
        _                                 => attr.ToString()
    };

    private static string GetAttributeGroup(CarAttribute attr) => attr switch
    {
        CarAttribute.SetupWindow or CarAttribute.TireManagement or CarAttribute.Reliability
            => "Management",
        CarAttribute.EnergyDeployment => "Conditional",
        _                             => "Pace"
    };

    private static string? ComputeOutcomeLabel(DevelopmentProject p) =>
        p.Status != ProjectStatus.Completed || p.ActualGain is null ? null :
        p.ActualGain.Value >= (int)(p.ExpectedGain * 1.1) ? "Exceeded" :
        p.ActualGain.Value >= (int)(p.ExpectedGain * 0.8) ? "Met" :
        "Underperformed";

    private static string FormatCurrency(decimal amount)
    {
        var abs = Math.Abs(amount);
        var sign = amount < 0 ? "-" : amount > 0 ? "+" : "";
        var formatted = abs >= 1_000_000m
            ? $"${abs / 1_000_000m:0.#}M"
            : abs >= 1_000m
                ? $"${abs / 1_000m:0.#}K"
                : $"${abs:0}";
        return sign + formatted;
    }
}
