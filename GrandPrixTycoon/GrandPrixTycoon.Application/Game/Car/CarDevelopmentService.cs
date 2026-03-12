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

    public async Task<CarOverviewVm> GetCarOverviewAsync(Guid gameId, CancellationToken ct = default)
    {
        var session = await GetSessionAsync(gameId, ct);
        var parts = await _carRepository.GetPartsForTeamAsync(gameId, session.TeamId, ct).ConfigureAwait(false);
        var partHistory = await _carRepository.GetPartHistoryForTeamAsync(gameId, session.TeamId, ct).ConfigureAwait(false);
        var completedProjects = await _carRepository
            .GetProjectsForTeamAsync(gameId, session.TeamId, ProjectStatus.Completed, ct)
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

        var strengths = attributes
            .OrderByDescending(a => a.Value)
            .Take(3)
            .Select(a => new CarInsightVm(
                a.Name,
                a.Value,
                GetAttributeAssessment(a.Value, positive: true)))
            .ToList();

        var weaknesses = attributes
            .OrderBy(a => a.Value)
            .Take(3)
            .Select(a => new CarInsightVm(
                a.Name,
                a.Value,
                GetAttributeAssessment(a.Value, positive: false)))
            .ToList();

        var areas = BuildAreaSummaries(attributes);
        var recentUpgrades = BuildRecentUpgrades(partHistory, completedProjects);
        var latestProjectById = completedProjects.ToDictionary(p => p.Id, p => p);
        var latestPartByCategory = partHistory
            .GroupBy(p => p.Category)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(p => p.Version).ToList());

        var partVms = parts
            .OrderBy(p => p.Category)
            .Select(p =>
            {
                latestPartByCategory.TryGetValue(p.Category, out var versions);
                var previous = versions?.Skip(1).FirstOrDefault();
                int? delta = previous is null ? null : p.OverallContribution - previous.OverallContribution;
                latestProjectById.TryGetValue(p.OriginProjectId ?? Guid.Empty, out var sourceProject);

                return new PartSummaryVm(
                    p.Id,
                    p.Name,
                    CarSeedService.FormatCategoryName(p.Category),
                    p.Category,
                    p.Version,
                    p.OverallContribution,
                    p.ReliabilityRating,
                    p.IntroducedDate.ToString("MMM yyyy"),
                    previous is not null,
                    delta is null ? null : FormatSignedNumber(delta.Value),
                    sourceProject?.Name);
            })
            .ToList();

        return new CarOverviewVm(
            snapshot.OverallRating,
            snapshot.ReliabilityRating,
            BuildProfileSummary(snapshot, areas),
            BuildInsightSummary(strengths, "Strongest"),
            BuildInsightSummary(weaknesses, "Needs work"),
            strengths,
            weaknesses,
            areas,
            attributes,
            recentUpgrades,
            partVms);
    }

    public async Task<DevelopmentPageVm> GetDevelopmentPageAsync(
        Guid gameId, CancellationToken ct = default)
    {
        var session = await GetSessionAsync(gameId, ct);
        var slug = await _slugResolver.ResolveSlugAsync(session.SeriesId, ct).ConfigureAwait(false);
        var profile = SeriesDevelopmentProfiles.GetProfile(slug);
        var finance = await _financeService.GetSnapshotAsync(gameId, ct).ConfigureAwait(false);

        var activeProjects = await _carRepository
            .GetProjectsForTeamAsync(gameId, session.TeamId, ProjectStatus.Active, ct)
            .ConfigureAwait(false);

        var completedProjects = await _carRepository
            .GetProjectsForTeamAsync(gameId, session.TeamId, ProjectStatus.Completed, ct)
            .ConfigureAwait(false);

        var failedProjects = await _carRepository
            .GetProjectsForTeamAsync(gameId, session.TeamId, ProjectStatus.Failed, ct)
            .ConfigureAwait(false);

        var cancelledProjects = await _carRepository
            .GetProjectsForTeamAsync(gameId, session.TeamId, ProjectStatus.Cancelled, ct)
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
            .Concat(cancelledProjects)
            .OrderByDescending(p => p.ActualCompletionDate)
            .Take(20)
            .Select(p => new CompletedProjectVm(
                p.Id,
                p.Name,
                FormatAreaName(p.Area),
                p.Status.ToString(),
                p.ActualGain is > 0 ? FormatSignedNumber(p.ActualGain.Value) : null,
                p.ActualCompletionDate?.ToString("MMM d, yyyy") ?? string.Empty,
                FormatCurrency(-p.ActualCostSoFar),
                ComputeOutcomeLabel(p)))
            .ToList();

        var blueprints = BuildProjectBlueprints(profile, slug, session.CurrentDate);
        var launchOptions = blueprints
            .Select(blueprint =>
            {
                var blockedReasons = GetLaunchBlockedReasons(
                    blueprint, profile, finance, activeProjects, totalCapacity, usedCapacity);

                return new LaunchOptionVm(
                    blueprint.TargetPartCategory,
                    blueprint.Area,
                    FormatAreaName(blueprint.Area),
                    blueprint.TargetPartCategory.HasValue
                        ? CarSeedService.FormatCategoryName(blueprint.TargetPartCategory.Value)
                        : null,
                    blueprint.Name,
                    blueprint.Description,
                    blueprint.DurationDays,
                    FormatCurrency(-blueprint.UpfrontCost),
                    FormatCurrency(-blueprint.TotalCost),
                    blueprint.ProjectedCompletionDate.ToString("MMM d, yyyy"),
                    blueprint.ExpectedGain,
                    blueprint.CapacityCost,
                    blockedReasons.Count == 0,
                    blockedReasons,
                    BuildProjectTags(blueprint, profile));
            })
            .OrderByDescending(o => o.CanLaunch)
            .ThenBy(o => o.AreaDisplay)
            .ThenBy(o => o.Name)
            .ToList();

        return new DevelopmentPageVm(
            finance.TreasuryDisplay,
            totalCapacity,
            usedCapacity,
            availableCapacity,
            profile.IsSpecSeries,
            profile.MaxParallelProjects,
            Math.Max(0, totalCapacity - profile.BaseCapacity),
            BuildCapacityWarning(profile, activeProjects.Count, availableCapacity),
            activeVms,
            historyVms,
            launchOptions);
    }

    public async Task<Guid> LaunchProjectAsync(
        Guid gameId, LaunchProjectRequest request, CancellationToken ct = default)
    {
        var session = await GetSessionAsync(gameId, ct);
        var slug = await _slugResolver.ResolveSlugAsync(session.SeriesId, ct).ConfigureAwait(false);
        var profile = SeriesDevelopmentProfiles.GetProfile(slug);
        var finance = await _financeService.GetSnapshotAsync(gameId, ct).ConfigureAwait(false);

        var activeProjects = await _carRepository
            .GetProjectsForTeamAsync(gameId, session.TeamId, ProjectStatus.Active, ct)
            .ConfigureAwait(false);

        var totalCapacity = await ComputeTotalCapacityAsync(gameId, session.TeamId, profile, ct);
        var usedCapacity = activeProjects.Sum(p => p.CapacityCost);

        var blueprint = BuildProjectBlueprints(profile, slug, session.CurrentDate)
            .FirstOrDefault(x => x.Area == request.Area && x.TargetPartCategory == request.TargetPartCategory)
            ?? throw new InvalidOperationException("This development project is not available in the current series.");

        await _financeService
            .EnsureCanCommitAsync(gameId, blueprint.UpfrontCost, $"launching {blueprint.Name}", ct)
            .ConfigureAwait(false);

        var blockedReasons = GetLaunchBlockedReasons(
            blueprint, profile, finance, activeProjects, totalCapacity, usedCapacity);

        if (blockedReasons.Count > 0)
            throw new InvalidOperationException(blockedReasons[0]);

        var name = request.CustomName ?? blueprint.Name;
        var project = new DevelopmentProject(
            Guid.NewGuid(),
            session.TeamId,
            name,
            blueprint.TargetPartCategory,
            blueprint.Area,
            session.CurrentDate,
            blueprint.ProjectedCompletionDate,
            blueprint.TotalCost,
            blueprint.ExpectedGain,
            blueprint.CapacityCost);

        await _carRepository.AddProjectAsync(gameId, project, ct).ConfigureAwait(false);

        project.AddCost(blueprint.UpfrontCost);
        await _carRepository.UpdateProjectAsync(gameId, project, ct).ConfigureAwait(false);

        await _financeService.RecordTransactionAsync(
            gameId,
            session.TeamId,
            -blueprint.UpfrontCost,
            TransactionCategory.DevelopmentSpending,
            $"R&D: {project.Name} (start)",
            effectiveDate: session.CurrentDate,
            ct: ct).ConfigureAwait(false);

        return project.Id;
    }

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

    public async Task<IReadOnlyList<CompletedProjectAdvanceItem>> ProcessCheckpointAsync(
        Guid gameId,
        DateOnly previousDate,
        TimeCheckpoint checkpoint,
        CancellationToken ct = default)
    {
        if (checkpoint.Type != TimeCheckpointType.ProjectCompletion)
            return [];

        return await ProcessDevelopmentProgressAsync(gameId, checkpoint.Date, ct).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<CompletedProjectAdvanceItem>> ProcessDevelopmentProgressAsync(
        Guid gameId,
        DateOnly checkpointDate,
        CancellationToken ct = default)
    {
        var allActive = await _carRepository.GetAllActiveProjectsAsync(gameId, ct)
            .ConfigureAwait(false);

        if (allActive.Count == 0)
            return [];

        var rng = new Random(HashCode.Combine(gameId, checkpointDate.DayNumber));
        var completedItems = new List<CompletedProjectAdvanceItem>();

        foreach (var teamGroup in allActive.GroupBy(p => p.TeamId))
        {
            var teamId = teamGroup.Key;
            var teamStaff = await _staffRepository.GetByTeamIdAsync(gameId, teamId, ct)
                .ConfigureAwait(false);

            var td = teamStaff.FirstOrDefault(s => s.Role == StaffRole.TechnicalDirector);
            var ce = teamStaff.FirstOrDefault(s => s.Role == StaffRole.ChiefEngineer);

            foreach (var project in teamGroup)
            {
                if (!project.IsDue(checkpointDate))
                    continue;

                var staffModifier = ComputeStaffModifier(project.Area, td, ce);
                var baseResult = project.ExpectedGain * staffModifier;
                var randomFactor = 0.6 + rng.NextDouble() * 0.4;
                var actualGain = Math.Clamp(
                    (int)Math.Round(baseResult * randomFactor),
                    0,
                    (int)(project.ExpectedGain * 1.3));

                if (actualGain <= 0)
                {
                    project.Fail(checkpointDate);
                }
                else
                {
                    project.Complete(actualGain, checkpointDate);

                    if (project.TargetPartCategory.HasValue)
                    {
                        await ApplyUpgradeToPartAsync(
                            gameId, teamId, project.TargetPartCategory.Value,
                            actualGain, project.Id, checkpointDate, ct).ConfigureAwait(false);
                    }
                    else
                    {
                        await ApplyAreaUpgradeAsync(
                            gameId, teamId, project.Area,
                            actualGain, project.Id, checkpointDate, ct).ConfigureAwait(false);
                    }
                }

                var remaining = project.EstimatedCost * 0.7m;
                project.AddCost(remaining);

                await _carRepository.UpdateProjectAsync(gameId, project, ct).ConfigureAwait(false);

                await _financeService.RecordTransactionAsync(
                    gameId,
                    teamId,
                    -remaining,
                    TransactionCategory.DevelopmentSpending,
                    $"R&D: {project.Name} ({project.Status.ToString().ToLowerInvariant()})",
                    effectiveDate: checkpointDate,
                    ct: ct).ConfigureAwait(false);

                completedItems.Add(new CompletedProjectAdvanceItem(
                    project.Id,
                    project.Name,
                    project.Status.ToString(),
                    project.ActualCompletionDate ?? checkpointDate,
                    project.ActualGain));
            }
        }

        return completedItems;
    }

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
        if (td is not null)
            bonus += td.Skills.OverallRating / 40;
        if (ce is not null)
            bonus += ce.Skills.OverallRating / 40;

        return profile.BaseCapacity + bonus;
    }

    private static double ComputeStaffModifier(
        DevelopmentArea area, StaffMember? td, StaffMember? ce)
    {
        if (td is null && ce is null)
            return 0.3;

        var relevantSkills = GetRelevantSkills(area);
        var skillValues = relevantSkills
            .Select(skill => Math.Max(
                td?.Skills.GetDomain(skill) ?? 0,
                ce?.Skills.GetDomain(skill) ?? 0))
            .ToList();

        if (skillValues.Count == 0)
            return 0.5;

        return Math.Clamp(skillValues.Average() / 80.0, 0.3, 1.5);
    }

    private static DomainSkill[] GetRelevantSkills(DevelopmentArea area) => area switch
    {
        DevelopmentArea.Aerodynamics => [DomainSkill.Aerodynamics, DomainSkill.Simulation],
        DevelopmentArea.Mechanical => [DomainSkill.VehicleDynamics, DomainSkill.Simulation],
        DevelopmentArea.Powertrain => [DomainSkill.PowerUnit, DomainSkill.Simulation],
        DevelopmentArea.Reliability => [DomainSkill.VehicleDynamics, DomainSkill.PowerUnit, DomainSkill.Aerodynamics],
        DevelopmentArea.Setup => [DomainSkill.VehicleDynamics, DomainSkill.Strategy],
        _ => [DomainSkill.Simulation]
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

        if (current is null)
            return;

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

    private async Task ApplyAreaUpgradeAsync(
        Guid gameId, int teamId, DevelopmentArea area,
        int gainAmount, Guid projectId, DateOnly currentDate, CancellationToken ct)
    {
        var relevantCategories = GetAreaCategories(area);
        if (relevantCategories.Count == 0)
            return;

        var teamParts = await _carRepository
            .GetPartsForTeamAsync(gameId, teamId, ct).ConfigureAwait(false);

        var weakest = teamParts
            .Where(p => relevantCategories.Contains(p.Category))
            .OrderBy(p => p.OverallContribution)
            .FirstOrDefault();

        if (weakest is null)
            return;

        var areaGain = Math.Max(1, gainAmount - 1);
        await ApplyUpgradeToPartAsync(
            gameId, teamId, weakest.Category,
            areaGain, projectId, currentDate, ct).ConfigureAwait(false);
    }

    private static IReadOnlyList<PartCategory> GetAreaCategories(DevelopmentArea area) => area switch
    {
        DevelopmentArea.Aerodynamics => [PartCategory.FrontWing, PartCategory.RearWing, PartCategory.Floor, PartCategory.Sidepods],
        DevelopmentArea.Mechanical => [PartCategory.Suspension, PartCategory.Brakes, PartCategory.Steering, PartCategory.Chassis],
        DevelopmentArea.Powertrain => [PartCategory.PowerUnit, PartCategory.Gearbox, PartCategory.Cooling],
        DevelopmentArea.Reliability => [PartCategory.Chassis, PartCategory.PowerUnit, PartCategory.Gearbox, PartCategory.Cooling, PartCategory.Brakes],
        DevelopmentArea.Setup => [PartCategory.Suspension, PartCategory.Steering, PartCategory.Chassis],
        _ => []
    };

    private static IReadOnlyList<ProjectBlueprint> BuildProjectBlueprints(
        SeriesDevelopmentProfile profile, string? slug, DateOnly currentDate)
    {
        var blueprints = new List<ProjectBlueprint>();

        foreach (var category in profile.DevelopableCategories.OrderBy(c => c))
        {
            var area = MapCategoryToArea(category);
            if (!profile.AllowedAreas.Contains(area))
                continue;

            var totalCost = GetBaseProjectCost(slug) * profile.ProjectCostMultiplier * GetAreaCostMultiplier(area);
            var durationDays = profile.BaseProjectDurationDays;

            blueprints.Add(new ProjectBlueprint(
                category,
                area,
                $"{CarSeedService.FormatCategoryName(category)} Upgrade",
                $"Improve the {CarSeedService.FormatCategoryName(category)} in the {FormatAreaName(area).ToLowerInvariant()} program.",
                durationDays,
                currentDate.AddDays(durationDays),
                totalCost,
                totalCost * 0.3m,
                5,
                2));
        }

        if (!profile.IsSpecSeries)
        {
            foreach (var area in profile.AllowedAreas.OrderBy(a => a))
            {
                if (area == DevelopmentArea.Reliability || area == DevelopmentArea.Setup)
                    continue;

                var durationDays = (int)Math.Ceiling(profile.BaseProjectDurationDays * 1.2);
                var totalCost = GetBaseProjectCost(slug) * profile.ProjectCostMultiplier
                    * GetAreaCostMultiplier(area) * 1.5m;

                blueprints.Add(new ProjectBlueprint(
                    null,
                    area,
                    $"{FormatAreaName(area)} Program",
                    $"General {FormatAreaName(area).ToLowerInvariant()} development across the whole package.",
                    durationDays,
                    currentDate.AddDays(durationDays),
                    totalCost,
                    totalCost * 0.3m,
                    3,
                    3));
            }
        }

        foreach (var area in new[] { DevelopmentArea.Reliability, DevelopmentArea.Setup })
        {
            if (!profile.AllowedAreas.Contains(area))
                continue;

            var durationDays = (int)Math.Ceiling(profile.BaseProjectDurationDays * 0.8);
            var totalCost = GetBaseProjectCost(slug) * profile.ProjectCostMultiplier * GetAreaCostMultiplier(area);

            blueprints.Add(new ProjectBlueprint(
                null,
                area,
                $"{FormatAreaName(area)} Focus",
                $"Cross-team work aimed at stronger {FormatAreaName(area).ToLowerInvariant()}.",
                durationDays,
                currentDate.AddDays(durationDays),
                totalCost,
                totalCost * 0.3m,
                3,
                2));
        }

        return blueprints;
    }

    private static List<string> GetLaunchBlockedReasons(
        ProjectBlueprint blueprint,
        SeriesDevelopmentProfile profile,
        FinanceSnapshotVm finance,
        IReadOnlyList<DevelopmentProject> activeProjects,
        int totalCapacity,
        int usedCapacity)
    {
        var reasons = new List<string>();

        if (!profile.AllowedAreas.Contains(blueprint.Area))
            reasons.Add("This series does not allow that development area.");

        if (blueprint.TargetPartCategory.HasValue &&
            !profile.DevelopableCategories.Contains(blueprint.TargetPartCategory.Value))
        {
            reasons.Add("This part is locked by the current series regulations.");
        }

        if (activeProjects.Count >= profile.MaxParallelProjects)
            reasons.Add($"Parallel project limit reached ({profile.MaxParallelProjects}).");

        if (usedCapacity + blueprint.CapacityCost > totalCapacity)
        {
            reasons.Add(
                $"Insufficient development capacity. Needs {blueprint.CapacityCost}, only {Math.Max(0, totalCapacity - usedCapacity)} free.");
        }

        if (finance.Treasury < blueprint.UpfrontCost)
        {
            reasons.Add(
                $"Not enough treasury for the upfront spend ({FormatCurrency(-blueprint.UpfrontCost)} now, {FormatCurrency(-blueprint.TotalCost)} total).");
        }

        if (finance.RestrictsDiscretionarySpending)
            reasons.Add(finance.RestrictionReason ?? "Treasury reserves are restricted for core operations.");

        if (finance.OperationsFailed)
            reasons.Add(finance.RestrictionReason ?? "Team finances have failed.");

        return reasons;
    }

    private static IReadOnlyList<string> BuildProjectTags(
        ProjectBlueprint blueprint,
        SeriesDevelopmentProfile profile)
    {
        var tags = new List<string>();

        if (profile.IsSpecSeries)
            tags.Add("Spec-limited");
        if (blueprint.TargetPartCategory is null)
            tags.Add("Program");
        if (blueprint.DurationDays >= 50)
            tags.Add("Long program");

        return tags;
    }

    private static string? BuildCapacityWarning(
        SeriesDevelopmentProfile profile,
        int activeProjectCount,
        int availableCapacity)
    {
        if (activeProjectCount >= profile.MaxParallelProjects)
            return $"Project limit reached: {profile.MaxParallelProjects} of {profile.MaxParallelProjects} slots filled.";
        if (availableCapacity <= 0)
            return "No development capacity is currently free.";

        return null;
    }

    private static IReadOnlyList<CarAreaSummaryVm> BuildAreaSummaries(
        IReadOnlyList<CarAttributeVm> attributes)
    {
        var definitions = new (string Name, CarAttribute[] Attributes)[]
        {
            ("Cornering Platform",
                [CarAttribute.EntryStability, CarAttribute.TurnInResponse,
                 CarAttribute.LowSpeedCornering, CarAttribute.MediumSpeedCornering,
                 CarAttribute.HighSpeedCornering, CarAttribute.HighSpeedStability,
                 CarAttribute.Traction]),
            ("Straight-Line Package",
                [CarAttribute.PowerOutput, CarAttribute.DragEfficiency, CarAttribute.EnergyDeployment]),
            ("Raceability",
                [CarAttribute.SetupWindow, CarAttribute.TireManagement, CarAttribute.Reliability])
        };

        return definitions
            .Select(def =>
            {
                var values = attributes
                    .Where(a => def.Attributes.Contains(a.Attribute))
                    .OrderByDescending(a => a.Value)
                    .ToList();

                if (values.Count == 0)
                    return null;

                var average = (int)Math.Round(values.Average(v => v.Value));
                return new CarAreaSummaryVm(
                    def.Name,
                    average,
                    GetAreaSummary(def.Name, average, values[0].Name),
                    values);
            })
            .Where(x => x is not null)
            .Cast<CarAreaSummaryVm>()
            .ToList();
    }

    private static List<RecentUpgradeVm> BuildRecentUpgrades(
        IReadOnlyList<PartSpec> partHistory,
        IReadOnlyList<DevelopmentProject> completedProjects)
    {
        var projectsById = completedProjects.ToDictionary(p => p.Id, p => p);

        return partHistory
            .GroupBy(p => p.Category)
            .Select(group =>
            {
                var versions = group.OrderByDescending(p => p.Version).ToList();
                var latest = versions.FirstOrDefault();
                var previous = versions.Skip(1).FirstOrDefault();

                if (latest is null || previous is null || latest.OriginProjectId is null)
                    return null;

                if (!projectsById.TryGetValue(latest.OriginProjectId.Value, out var project) ||
                    project.ActualCompletionDate is null ||
                    project.ActualGain is null)
                {
                    return null;
                }

                return new RecentUpgradeVm(
                    project.Id,
                    project.Name,
                    CarSeedService.FormatCategoryName(latest.Category),
                    project.ActualCompletionDate.Value.ToString("MMM d, yyyy"),
                    FormatSignedNumber(project.ActualGain.Value),
                    ComputeOutcomeLabel(project) ?? "Completed",
                    BuildUpgradeImpactSummary(latest, previous));
            })
            .Where(x => x is not null)
            .Cast<RecentUpgradeVm>()
            .OrderByDescending(x => ParseRecentUpgradeDate(x.CompletedDateDisplay))
            .Take(4)
            .ToList();
    }

    private static DateTime ParseRecentUpgradeDate(string value) =>
        DateTime.TryParse(value, out var parsed) ? parsed : DateTime.MinValue;

    private static string BuildUpgradeImpactSummary(PartSpec latest, PartSpec previous)
    {
        var changedAttributes = latest.AttributeContributions
            .Select(kv => new
            {
                Attribute = kv.Key,
                Delta = kv.Value - previous.AttributeContributions.GetValueOrDefault(kv.Key)
            })
            .Where(x => x.Delta > 0)
            .OrderByDescending(x => x.Delta)
            .Take(2)
            .ToList();

        if (changedAttributes.Count == 0)
        {
            var relDelta = latest.ReliabilityRating - previous.ReliabilityRating;
            return relDelta > 0
                ? $"Reliability improved by {relDelta}."
                : "Improved part version installed.";
        }

        return string.Join(" ", changedAttributes.Select(x =>
            $"{FormatAttributeName(x.Attribute)} {FormatSignedNumber(x.Delta)}."));
    }

    private static string BuildProfileSummary(CarSnapshot snapshot, IReadOnlyList<CarAreaSummaryVm> areas)
    {
        var bestArea = areas.OrderByDescending(a => a.AverageValue).FirstOrDefault();
        var weakestArea = areas.OrderBy(a => a.AverageValue).FirstOrDefault();

        if (bestArea is null || weakestArea is null)
            return "No technical profile available.";

        var reliabilityNote = snapshot.ReliabilityRating >= 70
            ? "Reliability is a strength."
            : snapshot.ReliabilityRating >= 50
                ? "Reliability is acceptable."
                : "Reliability needs protection.";

        return $"{GetOverallAssessment(snapshot.OverallRating)} Best area: {bestArea.Name.ToLowerInvariant()}. Weakest area: {weakestArea.Name.ToLowerInvariant()}. {reliabilityNote}";
    }

    private static string BuildInsightSummary(IReadOnlyList<CarInsightVm> insights, string prefix)
    {
        if (insights.Count == 0)
            return "No data";

        return $"{prefix}: {string.Join(", ", insights.Select(i => i.Label.ToLowerInvariant()))}.";
    }

    private static string GetOverallAssessment(int overall) => overall switch
    {
        >= 75 => "The package is already competitive across most operating windows.",
        >= 60 => "The package is serviceable, but gains are still available in clear bottleneck areas.",
        >= 45 => "The car is workable, but it still carries obvious weaknesses.",
        _ => "The car needs focused technical work before it can compete consistently."
    };

    private static string GetAreaSummary(string areaName, int average, string standoutAttribute) => average switch
    {
        >= 75 => $"{areaName} is a clear strength. {standoutAttribute} leads this area.",
        >= 60 => $"{areaName} is competitive, with {standoutAttribute} giving the best platform.",
        >= 45 => $"{areaName} is average and could be improved for cleaner race weekends.",
        _ => $"{areaName} is a vulnerability. {standoutAttribute} is the only real anchor here."
    };

    private static string GetAttributeAssessment(int value, bool positive) => positive
        ? value switch
        {
            >= 75 => "One of the strongest parts of the package.",
            >= 60 => "A dependable strength.",
            _ => "Better than the rest of the current package."
        }
        : value switch
        {
            < 45 => "One of the main bottlenecks right now.",
            < 60 => "Below the level of the rest of the package.",
            _ => "Still one of the softer spots on the current car."
        };

    private static DevelopmentArea MapCategoryToArea(PartCategory category) => category switch
    {
        PartCategory.FrontWing or PartCategory.RearWing or PartCategory.Floor or PartCategory.Sidepods
            => DevelopmentArea.Aerodynamics,
        PartCategory.PowerUnit or PartCategory.Gearbox or PartCategory.Cooling
            => DevelopmentArea.Powertrain,
        _ => DevelopmentArea.Mechanical
    };

    private static decimal GetAreaCostMultiplier(DevelopmentArea area) => area switch
    {
        DevelopmentArea.Powertrain => 1.5m,
        DevelopmentArea.Aerodynamics => 1.2m,
        DevelopmentArea.Mechanical => 0.8m,
        DevelopmentArea.Setup => 0.5m,
        DevelopmentArea.Reliability => 0.5m,
        _ => 1.0m
    };

    private static decimal GetBaseProjectCost(string? slug) => slug switch
    {
        SeriesSlug.F1 => 3_000_000m,
        SeriesSlug.F2 => 300_000m,
        SeriesSlug.F3 => 150_000m,
        SeriesSlug.FormulaE => 800_000m,
        SeriesSlug.IndyCar => 600_000m,
        _ => 500_000m
    };

    private static string FormatAreaName(DevelopmentArea area) => area switch
    {
        DevelopmentArea.Aerodynamics => "Aero",
        DevelopmentArea.Mechanical => "Mechanical",
        DevelopmentArea.Powertrain => "Powertrain",
        DevelopmentArea.Reliability => "Reliability",
        DevelopmentArea.Setup => "Setup",
        _ => area.ToString()
    };

    private static string FormatAttributeName(CarAttribute attr) => attr switch
    {
        CarAttribute.EntryStability => "Entry Stability",
        CarAttribute.TurnInResponse => "Turn-In Response",
        CarAttribute.LowSpeedCornering => "Low-Speed Cornering",
        CarAttribute.MediumSpeedCornering => "Mid-Speed Cornering",
        CarAttribute.HighSpeedCornering => "High-Speed Cornering",
        CarAttribute.HighSpeedStability => "High-Speed Stability",
        CarAttribute.Traction => "Traction",
        CarAttribute.PowerOutput => "Power Output",
        CarAttribute.DragEfficiency => "Drag Efficiency",
        CarAttribute.SetupWindow => "Setup Window",
        CarAttribute.TireManagement => "Tire Management",
        CarAttribute.Reliability => "Reliability",
        CarAttribute.EnergyDeployment => "Energy Deployment",
        _ => attr.ToString()
    };

    private static string GetAttributeGroup(CarAttribute attr) => attr switch
    {
        CarAttribute.SetupWindow or CarAttribute.TireManagement or CarAttribute.Reliability => "Management",
        CarAttribute.EnergyDeployment => "Conditional",
        _ => "Pace"
    };

    private static string? ComputeOutcomeLabel(DevelopmentProject project) =>
        project.Status != ProjectStatus.Completed || project.ActualGain is null ? null :
        project.ActualGain.Value >= (int)(project.ExpectedGain * 1.1) ? "Exceeded" :
        project.ActualGain.Value >= (int)(project.ExpectedGain * 0.8) ? "Met" :
        "Underperformed";

    private static string FormatCurrency(decimal amount)
    {
        var abs = Math.Abs(amount);
        var sign = amount < 0 ? "-" : amount > 0 ? "+" : string.Empty;
        var formatted = abs >= 1_000_000m
            ? $"${abs / 1_000_000m:0.#}M"
            : abs >= 1_000m
                ? $"${abs / 1_000m:0.#}K"
                : $"${abs:0}";
        return sign + formatted;
    }

    private static string FormatSignedNumber(int value) =>
        value > 0 ? $"+{value}" : value.ToString();

    private sealed record ProjectBlueprint(
        PartCategory? TargetPartCategory,
        DevelopmentArea Area,
        string Name,
        string Description,
        int DurationDays,
        DateOnly ProjectedCompletionDate,
        decimal TotalCost,
        decimal UpfrontCost,
        int ExpectedGain,
        int CapacityCost);
}
