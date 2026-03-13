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
    private readonly ITechnicalDepartmentEvaluator _technicalDepartmentEvaluator;
    private readonly ISeriesDevelopmentProfileValidator _seriesDevelopmentProfileValidator;

    public CarDevelopmentService(
        ICarRepository carRepository,
        IStaffRepository staffRepository,
        IGameSessionService sessionService,
        IFinanceService financeService,
        ISeriesSlugResolver slugResolver,
        ITechnicalDepartmentEvaluator technicalDepartmentEvaluator,
        ISeriesDevelopmentProfileValidator seriesDevelopmentProfileValidator)
    {
        _carRepository = carRepository ?? throw new ArgumentNullException(nameof(carRepository));
        _staffRepository = staffRepository ?? throw new ArgumentNullException(nameof(staffRepository));
        _sessionService = sessionService ?? throw new ArgumentNullException(nameof(sessionService));
        _financeService = financeService ?? throw new ArgumentNullException(nameof(financeService));
        _slugResolver = slugResolver ?? throw new ArgumentNullException(nameof(slugResolver));
        _technicalDepartmentEvaluator = technicalDepartmentEvaluator ?? throw new ArgumentNullException(nameof(technicalDepartmentEvaluator));
        _seriesDevelopmentProfileValidator = seriesDevelopmentProfileValidator ?? throw new ArgumentNullException(nameof(seriesDevelopmentProfileValidator));

        _seriesDevelopmentProfileValidator.ValidateOrThrow(
            SeriesDevelopmentProfiles.GetAllProfiles(),
            SeriesDevelopmentProfiles.GetDefaultProfile());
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
        var slug = await _slugResolver.ResolveSlugAsync(session.SeriesId, ct).ConfigureAwait(false) ?? "default";
        var profile = SeriesDevelopmentProfiles.GetProfile(slug);
        var finance = await _financeService.GetSnapshotAsync(gameId, ct).ConfigureAwait(false);
        var teamStaff = await _staffRepository.GetByTeamIdAsync(gameId, session.TeamId, ct).ConfigureAwait(false);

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

        var department = _technicalDepartmentEvaluator.Evaluate(slug, profile, teamStaff);
        var usedCapacity = activeProjects.Sum(p => p.CapacityCost);
        var totalCapacity = department.TotalCapacity;
        var availableCapacity = Math.Max(0, totalCapacity - usedCapacity);

        var activeVms = activeProjects
            .Select(p =>
            {
                var plan = p.ExecutionPlan ?? BuildFallbackExecutionPlan(p);
                return new ActiveProjectVm(
                    p.Id,
                    p.Name,
                    FormatAreaName(p.Area),
                    p.TargetPartCategory.HasValue ? CarSeedService.FormatCategoryName(p.TargetPartCategory.Value) : null,
                    p.ProgressPercent(session.CurrentDate),
                    p.ExpectedCompletionDate.ToString("MMM d, yyyy"),
                    FormatCurrency(-p.EstimatedCost),
                    p.CapacityCost,
                    FormatRange(plan.ExpectedGainMin, plan.ExpectedGainTarget, plan.ExpectedGainMax),
                    plan.LeadRoleDisplay,
                    plan.Summary,
                    RiskLabel(plan.UnderperformanceRiskPercent));
            })
            .ToList();

        var historyVms = completedProjects
            .Concat(failedProjects)
            .Concat(cancelledProjects)
            .OrderByDescending(p => p.ActualCompletionDate)
            .Take(20)
            .Select(p =>
            {
                var plan = p.ExecutionPlan ?? BuildFallbackExecutionPlan(p);
                var breakdown = p.OutcomeBreakdown ?? BuildFallbackOutcomeBreakdown(p, plan);
                return new CompletedProjectVm(
                    p.Id,
                    p.Name,
                    FormatAreaName(p.Area),
                    p.Status.ToString(),
                    p.ActualGain is > 0 ? FormatSignedNumber(p.ActualGain.Value) : null,
                    p.ActualCompletionDate?.ToString("MMM d, yyyy") ?? string.Empty,
                    FormatCurrency(-p.ActualCostSoFar),
                    breakdown.OutcomeLabel,
                    FormatRange(plan.ExpectedGainMin, plan.ExpectedGainTarget, plan.ExpectedGainMax),
                    breakdown.Summary,
                    breakdown.KeyFactors);
            })
            .ToList();

        var blueprints = BuildProjectBlueprints(profile, slug);
        var launchOptions = blueprints
            .Select(blueprint =>
            {
                var plan = BuildExecutionPlan(
                    blueprint,
                    department,
                    profile,
                    usedCapacity,
                    activeProjects.Count,
                    session.CurrentDate);

                var blockedReasons = GetLaunchBlockedReasons(
                    blueprint, plan, profile, finance, activeProjects, totalCapacity, usedCapacity);

                return new LaunchOptionVm(
                    blueprint.TargetPartCategory,
                    blueprint.Area,
                    FormatAreaName(blueprint.Area),
                    blueprint.TargetPartCategory.HasValue
                        ? CarSeedService.FormatCategoryName(blueprint.TargetPartCategory.Value)
                        : null,
                    blueprint.Name,
                    blueprint.Description,
                    plan.PlannedDurationDays,
                    FormatCurrency(-plan.UpfrontCost),
                    FormatCurrency(-plan.PlannedTotalCost),
                    session.CurrentDate.AddDays(plan.PlannedDurationDays).ToString("MMM d, yyyy"),
                    plan.ExpectedGainTarget,
                    FormatRange(plan.ExpectedGainMin, plan.ExpectedGainTarget, plan.ExpectedGainMax),
                    blueprint.CapacityCost,
                    plan.LeadRoleDisplay,
                    plan.Summary,
                    RiskLabel(plan.UnderperformanceRiskPercent),
                    blockedReasons.Count == 0,
                    blockedReasons,
                    BuildProjectTags(blueprint, profile, plan),
                    plan.PositiveFactors,
                    plan.RiskFactors);
            })
            .OrderByDescending(o => o.CanLaunch)
            .ThenBy(o => o.AreaDisplay)
            .ThenBy(o => o.Name)
            .ToList();

        var technicalRoleVms = department.RoleContributions
            .Select(x => new TechnicalRoleVm(
                x.RoleDisplay,
                x.StaffName,
                x.IsFilled,
                x.IsFilled ? CapabilityDisplay(x.CapabilityScore) : "Vacant",
                x.Summary))
            .ToList();

        return new DevelopmentPageVm(
            finance.TreasuryDisplay,
            totalCapacity,
            usedCapacity,
            availableCapacity,
            profile.IsSpecSeries,
            profile.MaxParallelProjects,
            Math.Max(0, totalCapacity - profile.BaseCapacity),
            department.Summary,
            department.Strengths,
            department.Risks,
            technicalRoleVms,
            BuildCapacityWarning(profile, activeProjects.Count, availableCapacity, department),
            activeVms,
            historyVms,
            launchOptions);
    }

    public async Task<Guid> LaunchProjectAsync(
        Guid gameId, LaunchProjectRequest request, CancellationToken ct = default)
    {
        var session = await GetSessionAsync(gameId, ct);
        var slug = await _slugResolver.ResolveSlugAsync(session.SeriesId, ct).ConfigureAwait(false) ?? "default";
        var profile = SeriesDevelopmentProfiles.GetProfile(slug);
        var finance = await _financeService.GetSnapshotAsync(gameId, ct).ConfigureAwait(false);
        var teamStaff = await _staffRepository.GetByTeamIdAsync(gameId, session.TeamId, ct).ConfigureAwait(false);

        var activeProjects = await _carRepository
            .GetProjectsForTeamAsync(gameId, session.TeamId, ProjectStatus.Active, ct)
            .ConfigureAwait(false);

        var usedCapacity = activeProjects.Sum(p => p.CapacityCost);
        var department = _technicalDepartmentEvaluator.Evaluate(slug, profile, teamStaff);
        var totalCapacity = department.TotalCapacity;

        var blueprint = BuildProjectBlueprints(profile, slug)
            .FirstOrDefault(x => x.Area == request.Area && x.TargetPartCategory == request.TargetPartCategory)
            ?? throw new InvalidOperationException("This development project is not available in the current series.");

        var plan = BuildExecutionPlan(
            blueprint,
            department,
            profile,
            usedCapacity,
            activeProjects.Count,
            session.CurrentDate);

        await _financeService
            .EnsureCanCommitAsync(gameId, plan.UpfrontCost, $"launching {blueprint.Name}", ct)
            .ConfigureAwait(false);

        var blockedReasons = GetLaunchBlockedReasons(
            blueprint, plan, profile, finance, activeProjects, totalCapacity, usedCapacity);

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
            session.CurrentDate.AddDays(plan.PlannedDurationDays),
            plan.PlannedTotalCost,
            plan.ExpectedGainTarget,
            blueprint.CapacityCost,
            executionPlan: plan);

        await _carRepository.AddProjectAsync(gameId, project, ct).ConfigureAwait(false);

        project.AddCost(plan.UpfrontCost);
        await _carRepository.UpdateProjectAsync(gameId, project, ct).ConfigureAwait(false);

        await _financeService.RecordTransactionAsync(
            gameId,
            session.TeamId,
            -plan.UpfrontCost,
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

    public async Task<int> GetAvailableCapacityAsync(Guid gameId, CancellationToken ct = default)
    {
        var session = await GetSessionAsync(gameId, ct);
        var slug = await _slugResolver.ResolveSlugAsync(session.SeriesId, ct).ConfigureAwait(false) ?? "default";
        var profile = SeriesDevelopmentProfiles.GetProfile(slug);
        var staff = await _staffRepository.GetByTeamIdAsync(gameId, session.TeamId, ct).ConfigureAwait(false);
        var department = _technicalDepartmentEvaluator.Evaluate(slug, profile, staff);

        var active = await _carRepository
            .GetProjectsForTeamAsync(gameId, session.TeamId, ProjectStatus.Active, ct)
            .ConfigureAwait(false);

        return Math.Max(0, department.TotalCapacity - active.Sum(p => p.CapacityCost));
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

        foreach (var project in allActive)
        {
            if (!project.IsDue(checkpointDate))
                continue;

            var plan = project.ExecutionPlan ?? BuildFallbackExecutionPlan(project);
            var outcome = ResolveOutcome(project, plan, rng);

            if (outcome.ActualGain <= 0)
            {
                project.Fail(checkpointDate, outcome);
            }
            else
            {
                project.Complete(outcome.ActualGain, checkpointDate, outcome);

                if (project.TargetPartCategory.HasValue)
                {
                    await ApplyUpgradeToPartAsync(
                        gameId,
                        project.TeamId,
                        project.TargetPartCategory.Value,
                        outcome.ActualGain,
                        project.Id,
                        checkpointDate,
                        ct).ConfigureAwait(false);
                }
                else
                {
                    await ApplyAreaUpgradeAsync(
                        gameId,
                        project.TeamId,
                        project.Area,
                        outcome.ActualGain,
                        project.Id,
                        checkpointDate,
                        ct).ConfigureAwait(false);
                }
            }

            var remaining = Math.Max(0m, plan.RemainingCost);
            if (remaining > 0)
                project.AddCost(remaining);

            await _carRepository.UpdateProjectAsync(gameId, project, ct).ConfigureAwait(false);

            if (remaining > 0)
            {
                await _financeService.RecordTransactionAsync(
                    gameId,
                    project.TeamId,
                    -remaining,
                    TransactionCategory.DevelopmentSpending,
                    $"R&D: {project.Name} ({project.Status.ToString().ToLowerInvariant()})",
                    effectiveDate: checkpointDate,
                    ct: ct).ConfigureAwait(false);
            }

            completedItems.Add(new CompletedProjectAdvanceItem(
                project.Id,
                project.Name,
                project.Status.ToString(),
                project.ActualCompletionDate ?? checkpointDate,
                project.ActualGain));
        }

        return completedItems;
    }

    private async Task<Domain.Game.GameSession> GetSessionAsync(Guid gameId, CancellationToken ct) =>
        await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
        ?? throw new InvalidOperationException($"Game session {gameId} not found.");

    private static DevelopmentExecutionPlan BuildExecutionPlan(
        ProjectBlueprint blueprint,
        TechnicalDepartmentSnapshot department,
        SeriesDevelopmentProfile profile,
        int usedCapacity,
        int activeProjectCount,
        DateOnly launchDate)
    {
        var assessment = department.GetAssessment(blueprint.Area);
        var loadPressure = department.TotalCapacity <= 0
            ? 1d
            : Math.Clamp((double)usedCapacity / Math.Max(department.TotalCapacity, 1), 0d, 1.35d);
        var parallelPressure = profile.MaxParallelProjects <= 0
            ? 1d
            : Math.Clamp((double)activeProjectCount / profile.MaxParallelProjects, 0d, 1.2d);

        var durationMultiplier = Math.Clamp(
            1.30 - (assessment.SpeedScore * 0.42) + (loadPressure * 0.22) + (parallelPressure * 0.08),
            0.72,
            1.55);

        var costMultiplier = Math.Clamp(
            1.18 - (assessment.EfficiencyScore * 0.20) + (loadPressure * 0.12),
            0.82,
            1.30);

        var qualityMultiplier = Math.Clamp(
            0.70 + (assessment.QualityScore * 0.58) - (loadPressure * 0.10),
            0.55,
            profile.IsSpecSeries ? 1.12 : 1.35);

        if (profile.IsSpecSeries && (blueprint.Area == DevelopmentArea.Setup || blueprint.Area == DevelopmentArea.Reliability))
            qualityMultiplier = Math.Min(1.18, qualityMultiplier + 0.05);

        var varianceWidth = Math.Clamp(
            0.30 - (assessment.VarianceControlScore * 0.12) + (loadPressure * 0.10) + (assessment.MissingLeadRole ? 0.06 : 0d),
            0.10,
            0.38);

        var plannedDurationDays = Math.Max(7, (int)Math.Ceiling(blueprint.BaseDurationDays * durationMultiplier));
        var plannedTotalCost = Math.Round(blueprint.BaseTotalCost * (decimal)costMultiplier, 2);
        var upfrontCost = Math.Round(plannedTotalCost * 0.30m, 2);
        var remainingCost = Math.Max(0m, plannedTotalCost - upfrontCost);
        var expectedGainTarget = Math.Max(1, (int)Math.Round(blueprint.BaseExpectedGain * qualityMultiplier));
        var expectedGainMin = Math.Max(0, (int)Math.Round(expectedGainTarget * (1d - varianceWidth)));
        var expectedGainMax = Math.Max(expectedGainTarget, (int)Math.Round(expectedGainTarget * (1d + (varianceWidth * 0.55d))));
        var underperformanceRisk = (int)Math.Round(Math.Clamp(
            18d + ((1d - assessment.VarianceControlScore) * 45d) + (loadPressure * 22d) + (assessment.MissingLeadRole ? 14d : 0d),
            8d,
            78d));

        var positiveFactors = assessment.PositiveFactors.ToList();
        var riskFactors = assessment.RiskFactors.ToList();

        if (loadPressure >= 0.70)
            riskFactors.Add("Current project load will slow delivery and widen downside risk.");
        else if (department.StaffCapacityBonus > 0)
            positiveFactors.Add($"Technical staffing adds {department.StaffCapacityBonus} capacity points to the base program.");

        if (profile.IsSpecSeries && blueprint.TargetPartCategory is not null)
            riskFactors.Add("Series rules narrow the upside available from hardware changes.");

        return new DevelopmentExecutionPlan(
            plannedDurationDays,
            plannedTotalCost,
            upfrontCost,
            remainingCost,
            expectedGainMin,
            expectedGainTarget,
            expectedGainMax,
            underperformanceRisk,
            department.TotalCapacity,
            usedCapacity,
            Math.Round(loadPressure, 2),
            BuildExecutionSummary(assessment, loadPressure, profile.IsSpecSeries, launchDate, plannedDurationDays),
            assessment.LeadRoleDisplay,
            assessment,
            positiveFactors,
            riskFactors);
    }

    private static DevelopmentExecutionPlan BuildFallbackExecutionPlan(DevelopmentProject project)
    {
        var areaAssessment = new TechnicalAreaAssessment(
            project.Area,
            FormatAreaName(project.Area),
            "Technical Lead",
            false,
            false,
            0.58,
            0.56,
            0.58,
            0.55,
            "Legacy project plan imported without full technical-department telemetry.",
            ["Legacy project data has no frozen technical snapshot."],
            []);

        var plannedDuration = Math.Max(7, project.TotalDays);
        var upFront = Math.Round(project.EstimatedCost * 0.30m, 2);
        var remaining = Math.Max(0m, project.EstimatedCost - Math.Max(project.ActualCostSoFar, upFront));

        return new DevelopmentExecutionPlan(
            plannedDuration,
            project.EstimatedCost,
            upFront,
            remaining,
            Math.Max(0, (int)Math.Round(project.ExpectedGain * 0.75)),
            project.ExpectedGain,
            Math.Max(project.ExpectedGain, (int)Math.Round(project.ExpectedGain * 1.15)),
            40,
            project.CapacityCost * 2,
            project.CapacityCost,
            0.50,
            "Legacy project plan imported without a launch-time execution snapshot.",
            areaAssessment.LeadRoleDisplay,
            areaAssessment,
            areaAssessment.PositiveFactors,
            areaAssessment.RiskFactors);
    }

    private static DevelopmentOutcomeBreakdown BuildFallbackOutcomeBreakdown(
        DevelopmentProject project,
        DevelopmentExecutionPlan plan)
    {
        var actual = project.ActualGain ?? 0;
        var label = actual <= 0
            ? "Failed"
            : actual >= (int)Math.Round(plan.ExpectedGainTarget * 1.08) ? "Exceeded"
            : actual >= (int)Math.Round(plan.ExpectedGainTarget * 0.90) ? "Met"
            : "Underperformed";

        return new DevelopmentOutcomeBreakdown(
            plan.ExpectedGainMin,
            plan.ExpectedGainTarget,
            plan.ExpectedGainMax,
            actual,
            plan.UnderperformanceRiskPercent,
            0.50,
            label,
            "Legacy project outcome imported without detailed execution telemetry.",
            ["Legacy project data uses fallback outcome interpretation."]);
    }

    private static DevelopmentOutcomeBreakdown ResolveOutcome(
        DevelopmentProject project,
        DevelopmentExecutionPlan plan,
        Random rng)
    {
        var roll = rng.NextDouble();
        var adjustedRoll = Math.Clamp(
            roll - ((plan.UnderperformanceRiskPercent / 100d) * 0.12d) + ((plan.AreaAssessment.VarianceControlScore - 0.60d) * 0.10d),
            0d,
            1d);

        var failureChance = plan.UnderperformanceRiskPercent switch
        {
            >= 72 => 0.06d,
            >= 60 => 0.03d,
            _ => 0d
        };

        if (plan.AreaAssessment.MissingLeadRole)
            failureChance += 0.02d;
        if (plan.LoadPressure >= 0.95d)
            failureChance += 0.01d;

        if (adjustedRoll <= failureChance)
        {
            return new DevelopmentOutcomeBreakdown(
                plan.ExpectedGainMin,
                plan.ExpectedGainTarget,
                plan.ExpectedGainMax,
                0,
                plan.UnderperformanceRiskPercent,
                Math.Round(roll, 3),
                "Failed",
                "The project missed its target window and delivered no usable on-car gain.",
                plan.RiskFactors.Take(3).DefaultIfEmpty("Execution risk materialized at completion.").ToList());
        }

        var actualGain = Math.Clamp(
            plan.ExpectedGainMin + (int)Math.Round((plan.ExpectedGainMax - plan.ExpectedGainMin) * adjustedRoll),
            0,
            plan.ExpectedGainMax);

        var label = actualGain >= (int)Math.Round(plan.ExpectedGainTarget * 1.08d)
            ? "Exceeded"
            : actualGain >= (int)Math.Round(plan.ExpectedGainTarget * 0.90d)
                ? "Met"
                : "Underperformed";

        var factors = new List<string>();
        if (label != "Underperformed")
            factors.AddRange(plan.PositiveFactors.Take(2));
        if (label != "Exceeded")
            factors.AddRange(plan.RiskFactors.Take(2));

        if (factors.Count == 0)
            factors.Add("Delivery landed close to the forecast range.");

        var summary = label switch
        {
            "Exceeded" => $"The department converted the brief into a stronger-than-forecast result for {project.Name}.",
            "Met" => $"The project landed near its launch forecast and produced a usable gain for {project.Name}.",
            _ => $"The project completed, but execution quality fell short of the original forecast for {project.Name}."
        };

        return new DevelopmentOutcomeBreakdown(
            plan.ExpectedGainMin,
            plan.ExpectedGainTarget,
            plan.ExpectedGainMax,
            actualGain,
            plan.UnderperformanceRiskPercent,
            Math.Round(roll, 3),
            label,
            summary,
            factors.Distinct().Take(3).ToList());
    }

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

        var newReliability = Math.Clamp(current.ReliabilityRating + Math.Max(1, gainAmount / 2), 1, 99);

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
        SeriesDevelopmentProfile profile, string? slug)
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
                totalCost,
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
                    totalCost,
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
                totalCost,
                3,
                2));
        }

        return blueprints;
    }

    private static List<string> GetLaunchBlockedReasons(
        ProjectBlueprint blueprint,
        DevelopmentExecutionPlan plan,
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

        if (finance.Treasury < plan.UpfrontCost)
        {
            reasons.Add(
                $"Not enough treasury for the upfront spend ({FormatCurrency(-plan.UpfrontCost)} now, {FormatCurrency(-plan.PlannedTotalCost)} total).");
        }

        if (finance.RestrictsDiscretionarySpending)
            reasons.Add(finance.RestrictionReason ?? "Treasury reserves are restricted for core operations.");

        if (finance.OperationsFailed)
            reasons.Add(finance.RestrictionReason ?? "Team finances have failed.");

        return reasons;
    }

    private static IReadOnlyList<string> BuildProjectTags(
        ProjectBlueprint blueprint,
        SeriesDevelopmentProfile profile,
        DevelopmentExecutionPlan plan)
    {
        var tags = new List<string>();

        if (profile.IsSpecSeries)
            tags.Add("Spec-limited");
        if (blueprint.TargetPartCategory is null)
            tags.Add("Program");
        if (plan.PlannedDurationDays >= 50)
            tags.Add("Long program");
        if (plan.UnderperformanceRiskPercent >= 55)
            tags.Add("Execution risk");
        if (plan.AreaAssessment.UsesProxyLead)
            tags.Add("Proxy-led");

        return tags;
    }

    private static string? BuildCapacityWarning(
        SeriesDevelopmentProfile profile,
        int activeProjectCount,
        int availableCapacity,
        TechnicalDepartmentSnapshot department)
    {
        if (activeProjectCount >= profile.MaxParallelProjects)
            return $"Project limit reached: {profile.MaxParallelProjects} of {profile.MaxParallelProjects} slots filled.";
        if (availableCapacity <= 0)
            return "No development capacity is currently free.";
        if (department.Risks.Count > 0)
            return department.Risks[0];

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

                var breakdown = project.OutcomeBreakdown ?? BuildFallbackOutcomeBreakdown(project, project.ExecutionPlan ?? BuildFallbackExecutionPlan(project));

                return new RecentUpgradeVm(
                    project.Id,
                    project.Name,
                    CarSeedService.FormatCategoryName(latest.Category),
                    project.ActualCompletionDate.Value.ToString("MMM d, yyyy"),
                    FormatSignedNumber(project.ActualGain.Value),
                    breakdown.OutcomeLabel,
                    BuildUpgradeImpactSummary(latest, previous),
                    breakdown.Summary);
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

    private static string BuildExecutionSummary(
        TechnicalAreaAssessment assessment,
        double loadPressure,
        bool isSpecSeries,
        DateOnly launchDate,
        int plannedDurationDays)
    {
        var timing = launchDate.AddDays(plannedDurationDays).ToString("MMM d");
        var pressureNote = loadPressure >= 0.75
            ? "Current department load is high."
            : "Current department load is manageable.";
        var rulesNote = isSpecSeries && (assessment.Area == DevelopmentArea.Setup || assessment.Area == DevelopmentArea.Reliability)
            ? "Series rules reward execution quality."
            : string.Empty;

        return $"{assessment.Summary} {pressureNote} Forecast completion {timing}. {rulesNote}".Trim();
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

    private static string CapabilityDisplay(double score) => score switch
    {
        >= 82d => "Elite",
        >= 70d => "Strong",
        >= 58d => "Solid",
        >= 45d => "Limited",
        _ => "Fragile"
    };

    private static string RiskLabel(int percent) => percent switch
    {
        >= 60 => $"High risk ({percent}%)",
        >= 40 => $"Medium risk ({percent}%)",
        _ => $"Low risk ({percent}%)"
    };

    private static string FormatRange(int min, int target, int max) => $"{min}-{target}-{max}";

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
        int BaseDurationDays,
        decimal BaseTotalCost,
        int BaseExpectedGain,
        int CapacityCost);
}
