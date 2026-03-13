using GrandPrixTycoon.Domain.Management.Car;
using GrandPrixTycoon.Domain.Management.Personnel;

namespace GrandPrixTycoon.Application.Game.Staff;

public sealed class TechnicalDepartmentEvaluator : ITechnicalDepartmentEvaluator
{
    private static readonly StaffRole[] RankedCapacityRoles =
    [
        StaffRole.TechnicalDirector,
        StaffRole.HeadOfVehiclePerformance,
        StaffRole.ChiefDesigner,
        StaffRole.ChiefAero,
        StaffRole.ChiefEngineer
    ];

    public TechnicalDepartmentSnapshot Evaluate(
        string seriesSlug,
        SeriesDevelopmentProfile developmentProfile,
        IReadOnlyList<StaffMember> staff)
    {
        var roleMap = staff
            .GroupBy(x => x.Role)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(GetPrimaryCapabilityScore).First());

        var roleContributions = RankedCapacityRoles
            .Select(role => BuildRoleContribution(role, roleMap.GetValueOrDefault(role)))
            .ToList();

        var capacityBonus = ComputeCapacityBonus(roleContributions);
        var areas = Enum.GetValues<DevelopmentArea>()
            .Select(area => BuildAreaAssessment(area, roleMap, developmentProfile))
            .ToList();

        var strengths = new List<string>();
        var risks = new List<string>();

        var bestArea = areas.OrderByDescending(x => x.QualityScore + x.SpeedScore).FirstOrDefault();
        if (bestArea is not null)
            strengths.Add($"{bestArea.AreaDisplay} work is backed by strong {bestArea.LeadRoleDisplay.ToLowerInvariant()} leadership.");

        if (roleMap.ContainsKey(StaffRole.TechnicalDirector))
            strengths.Add("Technical direction is in place, improving coordination across projects.");
        else
            risks.Add("No Technical Director is in place, so department-wide coordination is weak.");

        foreach (var area in areas.Where(x => x.MissingLeadRole).Take(2))
            risks.Add($"{area.AreaDisplay} lacks a dedicated {area.LeadRoleDisplay.ToLowerInvariant()} and will rely on proxy coverage.");

        var summary = developmentProfile.IsSpecSeries
            ? "Spec-series development depends more on execution discipline and integration than raw hardware freedom."
            : "Non-spec development is driven by specialist technical leadership and department coordination.";

        return new TechnicalDepartmentSnapshot(
            seriesSlug,
            developmentProfile.IsSpecSeries,
            developmentProfile.BaseCapacity + capacityBonus,
            capacityBonus,
            summary,
            strengths,
            risks,
            roleContributions,
            areas);
    }

    private static TechnicalRoleContribution BuildRoleContribution(StaffRole role, StaffMember? member)
    {
        if (member is null)
        {
            return new TechnicalRoleContribution(
                role,
                StaffRoleDisplay.ToDisplayString(role),
                false,
                false,
                null,
                0,
                0,
                "Vacant");
        }

        var capability = Math.Round(GetPrimaryCapabilityScore(member), 1);
        var capacityContribution = Math.Max(0, (int)Math.Floor((capability - 50d) / 18d));

        return new TechnicalRoleContribution(
            role,
            StaffRoleDisplay.ToDisplayString(role),
            true,
            false,
            member.FullName,
            capability,
            capacityContribution,
            $"{member.FullName} provides {CapabilityLabel(capability)} coverage.");
    }

    private static TechnicalAreaAssessment BuildAreaAssessment(
        DevelopmentArea area,
        IReadOnlyDictionary<StaffRole, StaffMember> roleMap,
        SeriesDevelopmentProfile developmentProfile)
    {
        var leadRole = GetLeadRole(area, developmentProfile.IsSpecSeries);
        var lead = ResolveLead(area, leadRole, roleMap);
        var td = roleMap.GetValueOrDefault(StaffRole.TechnicalDirector);
        var hvp = roleMap.GetValueOrDefault(StaffRole.HeadOfVehiclePerformance);
        var chiefDesigner = roleMap.GetValueOrDefault(StaffRole.ChiefDesigner);
        var chiefAero = roleMap.GetValueOrDefault(StaffRole.ChiefAero);
        var chiefEngineer = roleMap.GetValueOrDefault(StaffRole.ChiefEngineer);

        var loadIndependentSpeed = WeightedAverage(
            (lead.Score, 0.34),
            (Capability(StaffRole.TechnicalDirector, td), 0.28),
            (Capability(StaffRole.HeadOfVehiclePerformance, hvp), 0.24),
            (Capability(StaffRole.ChiefEngineer, chiefEngineer), 0.14));

        var efficiency = WeightedAverage(
            (lead.Score, 0.32),
            (Capability(StaffRole.TechnicalDirector, td), 0.24),
            (Capability(StaffRole.HeadOfVehiclePerformance, hvp), 0.24),
            (Capability(StaffRole.ChiefEngineer, chiefEngineer), 0.20));

        var quality = WeightedAverage(
            (lead.Score, 0.48),
            (Capability(StaffRole.TechnicalDirector, td), 0.18),
            (Capability(StaffRole.HeadOfVehiclePerformance, hvp), 0.20),
            (Capability(StaffRole.ChiefDesigner, chiefDesigner), area is DevelopmentArea.Mechanical or DevelopmentArea.Powertrain ? 0.14 : 0.07),
            (Capability(StaffRole.ChiefAero, chiefAero), area == DevelopmentArea.Aerodynamics ? 0.14 : 0.07));

        var variance = WeightedAverage(
            (Capability(StaffRole.TechnicalDirector, td), 0.34),
            (Capability(StaffRole.HeadOfVehiclePerformance, hvp), 0.30),
            (lead.Score, 0.20),
            (Capability(StaffRole.ChiefEngineer, chiefEngineer), 0.16));

        var positiveFactors = new List<string>();
        var riskFactors = new List<string>();

        if (lead.Member is not null)
            positiveFactors.Add($"{lead.Member.FullName} leads {area.ToString().ToLowerInvariant()} development as {StaffRoleDisplay.ToDisplayString(lead.Member.Role).ToLowerInvariant()}.");
        if (td is not null)
            positiveFactors.Add("Technical Director coordination supports delivery discipline across the program.");
        if (developmentProfile.IsSpecSeries && (area == DevelopmentArea.Setup || area == DevelopmentArea.Reliability))
            positiveFactors.Add("Series rules put more value on integration and execution than raw hardware freedom.");

        if (lead.IsProxy)
            riskFactors.Add($"{StaffRoleDisplay.ToDisplayString(leadRole)} is vacant, so the project will rely on proxy coverage.");
        if (td is null)
            riskFactors.Add("No Technical Director is in place to coordinate the technical group.");
        if (area == DevelopmentArea.Aerodynamics && chiefAero is null && !developmentProfile.IsSpecSeries)
            riskFactors.Add("No dedicated aero lead is available for specialist aerodynamic work.");

        quality *= lead.IsProxy ? 0.92 : 1.0;
        efficiency *= lead.IsProxy ? 0.95 : 1.0;
        variance *= lead.IsProxy ? 0.90 : 1.0;
        loadIndependentSpeed *= lead.IsProxy ? 0.94 : 1.0;

        return new TechnicalAreaAssessment(
            area,
            FormatAreaName(area),
            StaffRoleDisplay.ToDisplayString(leadRole),
            lead.Member is null || lead.Member.Role != leadRole,
            lead.IsProxy,
            Normalize(loadIndependentSpeed),
            Normalize(efficiency),
            Normalize(quality),
            Normalize(variance),
            BuildAreaSummary(area, developmentProfile.IsSpecSeries, lead, td),
            positiveFactors,
            riskFactors);
    }

    private static (StaffMember? Member, double Score, bool IsProxy) ResolveLead(
        DevelopmentArea area,
        StaffRole leadRole,
        IReadOnlyDictionary<StaffRole, StaffMember> roleMap)
    {
        if (roleMap.TryGetValue(leadRole, out var direct))
            return (direct, Capability(leadRole, direct), false);

        foreach (var proxyRole in GetProxyRoles(area))
        {
            if (!roleMap.TryGetValue(proxyRole, out var proxy))
                continue;

            return (proxy, Capability(proxyRole, proxy) * 0.82, true);
        }

        return (null, 25d, false);
    }

    private static StaffRole GetLeadRole(DevelopmentArea area, bool isSpecSeries) => area switch
    {
        DevelopmentArea.Aerodynamics => isSpecSeries ? StaffRole.HeadOfVehiclePerformance : StaffRole.ChiefAero,
        DevelopmentArea.Mechanical => isSpecSeries ? StaffRole.HeadOfVehiclePerformance : StaffRole.ChiefDesigner,
        DevelopmentArea.Powertrain => isSpecSeries ? StaffRole.HeadOfVehiclePerformance : StaffRole.ChiefDesigner,
        DevelopmentArea.Reliability => StaffRole.HeadOfVehiclePerformance,
        DevelopmentArea.Setup => StaffRole.HeadOfVehiclePerformance,
        _ => StaffRole.TechnicalDirector
    };

    private static IReadOnlyList<StaffRole> GetProxyRoles(DevelopmentArea area) => area switch
    {
        DevelopmentArea.Aerodynamics => [StaffRole.TechnicalDirector, StaffRole.HeadOfVehiclePerformance, StaffRole.ChiefEngineer],
        DevelopmentArea.Mechanical => [StaffRole.TechnicalDirector, StaffRole.HeadOfVehiclePerformance, StaffRole.ChiefEngineer],
        DevelopmentArea.Powertrain => [StaffRole.TechnicalDirector, StaffRole.HeadOfVehiclePerformance, StaffRole.ChiefEngineer],
        DevelopmentArea.Reliability => [StaffRole.ChiefEngineer, StaffRole.TechnicalDirector],
        DevelopmentArea.Setup => [StaffRole.ChiefEngineer, StaffRole.TechnicalDirector],
        _ => [StaffRole.TechnicalDirector]
    };

    private static int ComputeCapacityBonus(IReadOnlyList<TechnicalRoleContribution> contributions)
    {
        var ranked = contributions
            .Where(x => x.IsFilled)
            .OrderByDescending(x => x.CapabilityScore)
            .ToList();

        var multipliers = new[] { 1.0, 0.65, 0.4, 0.25, 0.15 };
        double total = 0;
        for (int i = 0; i < ranked.Count; i++)
        {
            total += ranked[i].CapacityContribution * multipliers[Math.Min(i, multipliers.Length - 1)];
        }

        return (int)Math.Round(total, MidpointRounding.AwayFromZero);
    }

    private static double GetPrimaryCapabilityScore(StaffMember member) => member.Role switch
    {
        StaffRole.TechnicalDirector => WeightedAverage(
            (member.Skills.GetCore(CoreSkill.Leadership), 0.20),
            (member.Skills.GetCore(CoreSkill.Analysis), 0.20),
            (member.Skills.GetCore(CoreSkill.Discipline), 0.18),
            (member.Skills.GetCore(CoreSkill.Communication), 0.12),
            (member.Skills.GetDomain(DomainSkill.Simulation), 0.18),
            (member.Skills.GetDomain(DomainSkill.VehicleDynamics), 0.12)),
        StaffRole.ChiefDesigner => WeightedAverage(
            (member.Skills.GetCore(CoreSkill.Creativity), 0.25),
            (member.Skills.GetCore(CoreSkill.Analysis), 0.20),
            (member.Skills.GetDomain(DomainSkill.VehicleDynamics), 0.25),
            (member.Skills.GetDomain(DomainSkill.PowerUnit), 0.15),
            (member.Skills.GetDomain(DomainSkill.Simulation), 0.15)),
        StaffRole.ChiefAero => WeightedAverage(
            (member.Skills.GetCore(CoreSkill.Creativity), 0.22),
            (member.Skills.GetCore(CoreSkill.Analysis), 0.18),
            (member.Skills.GetDomain(DomainSkill.Aerodynamics), 0.38),
            (member.Skills.GetDomain(DomainSkill.Simulation), 0.22)),
        StaffRole.HeadOfVehiclePerformance => WeightedAverage(
            (member.Skills.GetCore(CoreSkill.Analysis), 0.18),
            (member.Skills.GetCore(CoreSkill.Discipline), 0.18),
            (member.Skills.GetCore(CoreSkill.Communication), 0.14),
            (member.Skills.GetDomain(DomainSkill.VehicleDynamics), 0.26),
            (member.Skills.GetDomain(DomainSkill.Simulation), 0.24)),
        StaffRole.ChiefEngineer => WeightedAverage(
            (member.Skills.GetCore(CoreSkill.Analysis), 0.18),
            (member.Skills.GetCore(CoreSkill.Discipline), 0.18),
            (member.Skills.GetCore(CoreSkill.Communication), 0.16),
            (member.Skills.GetDomain(DomainSkill.VehicleDynamics), 0.24),
            (member.Skills.GetDomain(DomainSkill.Simulation), 0.14),
            (member.Skills.GetDomain(DomainSkill.Strategy), 0.10)),
        _ => member.Skills.OverallRating
    };

    private static double Capability(StaffRole role, StaffMember? member) =>
        member is null ? 30d : GetPrimaryCapabilityScore(member);

    private static double WeightedAverage(params (double Value, double Weight)[] items)
    {
        var weight = items.Sum(x => x.Weight);
        if (weight <= 0)
            return 0;

        return items.Sum(x => x.Value * x.Weight) / weight;
    }

    private static double Normalize(double score) =>
        Math.Clamp(score / 100d, 0.30, 0.98);

    private static string CapabilityLabel(double score) => score switch
    {
        >= 82d => "elite",
        >= 70d => "strong",
        >= 58d => "solid",
        >= 45d => "limited",
        _ => "fragile"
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

    private static string BuildAreaSummary(
        DevelopmentArea area,
        bool isSpecSeries,
        (StaffMember? Member, double Score, bool IsProxy) lead,
        StaffMember? technicalDirector)
    {
        var baseSummary = isSpecSeries && (area == DevelopmentArea.Setup || area == DevelopmentArea.Reliability)
            ? "Execution quality matters more than raw hardware freedom here."
            : "Specialist technical quality will shape how much of the headline gain is actually delivered.";

        if (lead.Member is null)
            return $"{baseSummary} No dedicated lead is in place for this area.";

        if (lead.IsProxy)
            return $"{baseSummary} {lead.Member.FullName} is covering the brief as a proxy.";

        if (technicalDirector is null)
            return $"{baseSummary} Dedicated area leadership exists, but overall coordination is weaker without a Technical Director.";

        return $"{baseSummary} {lead.Member.FullName} and {technicalDirector.FullName} give this area stable leadership.";
    }
}
