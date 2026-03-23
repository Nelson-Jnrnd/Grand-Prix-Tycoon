using GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;
using GrandPrixTycoon.Domain.Management.Car;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

public sealed class RaceWeekendSimulationBridge : IRaceWeekendSimulationBridge
{
    private readonly IDriverSimulationPipeline _driverSimulationPipeline;

    public RaceWeekendSimulationBridge()
        : this(new DriverSimulationPipeline())
    {
    }

    public RaceWeekendSimulationBridge(IDriverSimulationPipeline driverSimulationPipeline)
    {
        _driverSimulationPipeline = driverSimulationPipeline ?? throw new ArgumentNullException(nameof(driverSimulationPipeline));
    }

    public SimulationBridgeResult Build(RaceWeekendSimulationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var entrants = context.Entrants
            .Select(entrant => BuildEntrantProfile(context, entrant))
            .ToList();

        return new SimulationBridgeResult(
            context.SeriesSlug,
            context.SeriesProfile,
            context.TrackProfile,
            entrants);
    }

    private EntrantEventPerformanceProfile BuildEntrantProfile(
        RaceWeekendSimulationContext context,
        SimulationEntrant entrant)
    {
        var shellAggregation = ExecuteDriverModel(context, entrant);
        var effectivePerformance = new MinisectorPerformanceProfile(
            EntryLow: BuildScore(context, shellAggregation, MinisectorPhase.Entry, MinisectorSpeedClass.Low),
            EntryMedium: BuildScore(context, shellAggregation, MinisectorPhase.Entry, MinisectorSpeedClass.Medium),
            EntryHigh: BuildScore(context, shellAggregation, MinisectorPhase.Entry, MinisectorSpeedClass.High),
            ApexLow: BuildScore(context, shellAggregation, MinisectorPhase.Apex, MinisectorSpeedClass.Low),
            ApexMedium: BuildScore(context, shellAggregation, MinisectorPhase.Apex, MinisectorSpeedClass.Medium),
            ApexHigh: BuildScore(context, shellAggregation, MinisectorPhase.Apex, MinisectorSpeedClass.High),
            ExitLow: BuildScore(context, shellAggregation, MinisectorPhase.Exit, MinisectorSpeedClass.Low),
            ExitMedium: BuildScore(context, shellAggregation, MinisectorPhase.Exit, MinisectorSpeedClass.Medium),
            ExitHigh: BuildScore(context, shellAggregation, MinisectorPhase.Exit, MinisectorSpeedClass.High),
            StraightLow: BuildScore(context, shellAggregation, MinisectorPhase.Straight, MinisectorSpeedClass.Low),
            StraightMedium: BuildScore(context, shellAggregation, MinisectorPhase.Straight, MinisectorSpeedClass.Medium),
            StraightHigh: BuildScore(context, shellAggregation, MinisectorPhase.Straight, MinisectorSpeedClass.High));

        var setupExtraction = BuildSetupExtraction(context.SeriesProfile, shellAggregation);
        var consistencyRetention = BuildConsistencyRetention(context.SeriesProfile, shellAggregation);
        var racePaceRetention = BuildRacePaceRetention(context, shellAggregation);
        var reliabilityBuffer = BuildReliabilityBuffer(context.SeriesProfile, shellAggregation);
        var trackTireStress = context.TrackProfile.Minisectors.Sum(x => x.Weight * x.TireStress);
        var trackReliabilityStress = context.TrackProfile.Minisectors.Sum(x => x.Weight * x.ReliabilityStress);

        var baseDemandScore = context.TrackProfile.Minisectors.Sum(
            minisector => effectivePerformance.Resolve(minisector.Phase, minisector.SpeedClass) * minisector.Weight);

        var qualifyingPace = baseDemandScore * setupExtraction;
        var racePace = baseDemandScore * setupExtraction * consistencyRetention * racePaceRetention;

        var deratingExposure = Math.Clamp(
            (1.05 - reliabilityBuffer) * trackReliabilityStress * context.SeriesProfile.DeratingRiskScale,
            0.01,
            0.24);

        var failureExposure = Math.Clamp(
            (1.02 - reliabilityBuffer) * trackReliabilityStress * context.SeriesProfile.FailureRiskScale,
            0.01,
            0.20);

        var modifiers = new EntrantModifierProfile(
            setupExtraction,
            consistencyRetention,
            racePaceRetention,
            reliabilityBuffer);

        var sessionPace = new EntrantSessionPaceProfile(
            qualifyingPace,
            racePace,
            DegradationResistance: Math.Clamp(racePaceRetention / Math.Max(trackTireStress, 0.25), 0.80, 1.20),
            DeratingExposure: deratingExposure,
            FailureExposure: failureExposure);

        var explanation = BuildExplanation(
            context,
            shellAggregation.FinalEntrant,
            modifiers,
            trackTireStress,
            trackReliabilityStress);

        return new EntrantEventPerformanceProfile(
            shellAggregation.FinalEntrant,
            shellAggregation.FinalEntrant.CarSnapshot.Attributes,
            effectivePerformance,
            modifiers,
            sessionPace,
            explanation);
    }

    private DriverShellAggregation ExecuteDriverModel(
        RaceWeekendSimulationContext context,
        SimulationEntrant entrant)
    {
        var currentEntrant = entrant;
        var results = new List<DriverMinisectorExecutionResult>();

        for (var index = 0; index < context.TrackProfile.Minisectors.Count; index++)
        {
            var minisector = context.TrackProfile.Minisectors[index];
            var request = new DriverMinisectorExecutionRequest(
                currentEntrant,
                context.SeriesProfile,
                minisector,
                new LapContext(1, FuelMassKg: 0d, TrafficDensity: 0d),
                index,
                context.BaseSeed,
                Math.Max(50d, minisector.Weight * DriverSimulationPlaceholderDefaults.EstimatedLapLengthMeters),
                Math.Max(1d, minisector.Weight * DriverSimulationPlaceholderDefaults.EstimatedLapTimeSeconds));

            var result = _driverSimulationPipeline.ExecuteMinisector(request);
            results.Add(result);
            currentEntrant = result.UpdatedEntrant;
        }

        return new DriverShellAggregation(currentEntrant, results);
    }

    private static double BuildScore(
        RaceWeekendSimulationContext context,
        DriverShellAggregation shellAggregation,
        MinisectorPhase phase,
        MinisectorSpeedClass speedClass)
    {
        var key = new MinisectorKey(phase, speedClass);
        var weights = GetWeights(key, context.SeriesProfile.UsesEnergyDeployment);
        var weightedCarScore = weights.Sum(x => GetCar(shellAggregation.FinalEntrant.CarSnapshot, x.Attribute) * x.Weight);
        var hardwareDelta = weightedCarScore - 50d;
        var hardwareFactor = context.SeriesProfile.HardwareDifferentiationFactor *
            (context.SeriesProfile.IsSpecSeries ? context.SeriesProfile.SpecPerformanceCompression : 1.0);
        var compressedScore = 50d + (hardwareDelta * hardwareFactor);
        var phaseExecutionQuality = ResolvePhaseExecutionQuality(shellAggregation, phase, speedClass);
        var driverModifier = ResolveDriverModifier(phaseExecutionQuality, phase);
        var setupOffset = shellAggregation.FinalEntrant.DriverFoundation.ExternalContextRefs
            .SetupBalanceState.MinisectorOffsets?.GetValueOrDefault(key) ?? 0d;

        return Math.Clamp((compressedScore + setupOffset) * driverModifier, 1d, 99d);
    }

    private static double BuildSetupExtraction(
        SeriesSimulationProfile seriesProfile,
        DriverShellAggregation shellAggregation)
    {
        var setupWindow = Scale(shellAggregation.FinalEntrant.CarSnapshot, CarAttribute.SetupWindow, 0.92, 1.08);
        var shellSetupExtraction = WeightedAverage(shellAggregation.Results, x => x.BaselinePerformanceOutput.SetupExtraction, 1.0);
        var blended = 1.0 + ((setupWindow * shellSetupExtraction) - 1.0) * seriesProfile.SetupInfluence;
        return Math.Clamp(blended, 0.88, 1.12);
    }

    private static double BuildConsistencyRetention(
        SeriesSimulationProfile seriesProfile,
        DriverShellAggregation shellAggregation)
    {
        var shellConsistency = WeightedAverage(shellAggregation.Results, x => x.BaselinePerformanceOutput.ConsistencyRetention, 1.0);
        var setupWindow = Scale(shellAggregation.FinalEntrant.CarSnapshot, CarAttribute.SetupWindow, 0.98, 1.03);
        var blended = 1.0 + (((shellConsistency * setupWindow) - 1.0) * seriesProfile.SetupInfluence);
        return Math.Clamp(blended, 0.92, 1.08);
    }

    private static double BuildRacePaceRetention(
        RaceWeekendSimulationContext context,
        DriverShellAggregation shellAggregation)
    {
        var carRetention = Scale(shellAggregation.FinalEntrant.CarSnapshot, CarAttribute.TireManagement, 0.95, 1.06);
        var driverRetention = WeightedAverage(shellAggregation.Results, x => x.BaselinePerformanceOutput.TireRetentionFactor, 1.0);
        var trackTireStress = context.TrackProfile.Minisectors.Sum(x => x.Weight * x.TireStress);
        var stressPenalty = 1.0 - (trackTireStress * 0.08 * context.SeriesProfile.TireInfluence);
        var blended = 1.0 + (((carRetention * driverRetention * stressPenalty) - 1.0)
            * context.SeriesProfile.TireInfluence);
        return Math.Clamp(blended, 0.90, 1.10);
    }

    private static double BuildReliabilityBuffer(
        SeriesSimulationProfile seriesProfile,
        DriverShellAggregation shellAggregation)
    {
        var carReliability = Scale(
            (shellAggregation.FinalEntrant.CarSnapshot.ReliabilityRating +
             GetCar(shellAggregation.FinalEntrant.CarSnapshot, CarAttribute.Reliability)) / 2.0,
            0.78,
            1.08);

        var shellReliability = WeightedAverage(shellAggregation.Results, x => x.BaselinePerformanceOutput.ReliabilityBuffer, 1.0);
        var blended = 1.0 + (((carReliability * shellReliability) - 1.0) * seriesProfile.ReliabilityInfluence);
        return Math.Clamp(blended, 0.75, 1.10);
    }

    private static double ResolvePhaseExecutionQuality(
        DriverShellAggregation shellAggregation,
        MinisectorPhase phase,
        MinisectorSpeedClass speedClass)
    {
        var matching = shellAggregation.Results
            .Where(x => x.Minisector.Phase == phase && x.Minisector.SpeedClass == speedClass)
            .ToList();

        if (matching.Count == 0)
            return ResolveFallbackExecutionQuality(shellAggregation.FinalEntrant, phase);

        var totalWeight = matching.Sum(x => x.Minisector.Weight);
        if (totalWeight <= 0d)
            return ResolveFallbackExecutionQuality(shellAggregation.FinalEntrant, phase);

        return matching.Sum(x => x.BaselinePerformanceOutput.ActivePhaseExecutionQuality * x.Minisector.Weight) / totalWeight;
    }

    private static double ResolveFallbackExecutionQuality(
        SimulationEntrant entrant,
        MinisectorPhase phase) =>
        phase switch
        {
            MinisectorPhase.Entry => entrant.DriverFoundation.Driver.ProfileTruth.PaceProfile.EntryExecutionBaseline,
            MinisectorPhase.Apex => entrant.DriverFoundation.Driver.ProfileTruth.PaceProfile.ApexExecutionBaseline,
            MinisectorPhase.Exit => entrant.DriverFoundation.Driver.ProfileTruth.PaceProfile.ExitExecutionBaseline,
            _ => entrant.DriverFoundation.Driver.ProfileTruth.PaceProfile.StraightExecutionBaseline
        };

    private static double WeightedAverage(
        IReadOnlyList<DriverMinisectorExecutionResult> results,
        Func<DriverMinisectorExecutionResult, double> selector,
        double fallbackValue)
    {
        if (results.Count == 0)
            return fallbackValue;

        var totalWeight = results.Sum(x => x.Minisector.Weight);
        if (totalWeight <= 0d)
            return fallbackValue;

        return results.Sum(x => selector(x) * x.Minisector.Weight) / totalWeight;
    }

    private static EntrantPerformanceExplanation BuildExplanation(
        RaceWeekendSimulationContext context,
        SimulationEntrant entrant,
        EntrantModifierProfile modifiers,
        double trackTireStress,
        double trackReliabilityStress)
    {
        var attributeDemand = new Dictionary<CarAttribute, double>();

        foreach (var minisector in context.TrackProfile.Minisectors)
        {
            foreach (var (attribute, weight) in GetWeights(
                         new MinisectorKey(minisector.Phase, minisector.SpeedClass),
                         context.SeriesProfile.UsesEnergyDeployment))
            {
                attributeDemand[attribute] = attributeDemand.GetValueOrDefault(attribute) + (weight * minisector.Weight);
            }
        }

        var scored = attributeDemand
            .Select(x => new
            {
                x.Key,
                Weight = x.Value,
                Value = GetCar(entrant.CarSnapshot, x.Key),
                WeightedValue = x.Value * GetCar(entrant.CarSnapshot, x.Key)
            })
            .Where(x => x.Weight > 0)
            .OrderByDescending(x => x.WeightedValue)
            .ToList();

        var strengths = scored
            .Take(3)
            .Select(x => $"{FormatAttributeName(x.Key)} supports this track.")
            .ToList();

        var weaknesses = scored
            .OrderBy(x => x.Value)
            .Take(3)
            .Select(x => $"{FormatAttributeName(x.Key)} is a limiting factor here.")
            .ToList();

        var modifierNotes = new List<string>
        {
            modifiers.SetupExtraction >= 1.01
                ? "Setup window should let the team access a strong share of the car's pace."
                : "Narrow setup extraction reduces how much of the raw package can be used cleanly.",
            trackTireStress >= 0.09
                ? "This event puts visible stress on tire retention."
                : "Tire stress is moderate enough that raw pace matters more than retention.",
            trackReliabilityStress >= 0.09
                ? "Reliability stress is meaningful on this layout."
                : "Reliability pressure is present but not the main differentiator."
        };

        if (!context.SeriesProfile.UsesEnergyDeployment)
            modifierNotes.Add("Energy deployment is inactive in this series profile.");

        return new EntrantPerformanceExplanation(strengths, weaknesses, modifierNotes);
    }

    private static double ResolveDriverModifier(double phaseExecutionQuality, MinisectorPhase phase) =>
        phase switch
        {
            MinisectorPhase.Entry => Scale(phaseExecutionQuality, 0.96, 1.05),
            MinisectorPhase.Apex => Scale(phaseExecutionQuality, 0.96, 1.05),
            MinisectorPhase.Exit => Scale(phaseExecutionQuality, 0.96, 1.05),
            _ => Scale(phaseExecutionQuality, 0.97, 1.04)
        };

    private static IReadOnlyList<(CarAttribute Attribute, double Weight)> GetWeights(
        MinisectorKey key,
        bool usesEnergyDeployment) =>
        (key.Phase, key.SpeedClass) switch
        {
            (MinisectorPhase.Entry, MinisectorSpeedClass.Low) =>
                [
                    (CarAttribute.EntryStability, 0.40),
                    (CarAttribute.TurnInResponse, 0.30),
                    (CarAttribute.LowSpeedCornering, 0.20),
                    (CarAttribute.Traction, 0.10)
                ],
            (MinisectorPhase.Entry, MinisectorSpeedClass.Medium) =>
                [
                    (CarAttribute.EntryStability, 0.35),
                    (CarAttribute.TurnInResponse, 0.30),
                    (CarAttribute.MediumSpeedCornering, 0.25),
                    (CarAttribute.HighSpeedStability, 0.10)
                ],
            (MinisectorPhase.Entry, MinisectorSpeedClass.High) =>
                [
                    (CarAttribute.EntryStability, 0.35),
                    (CarAttribute.HighSpeedStability, 0.30),
                    (CarAttribute.TurnInResponse, 0.15),
                    (CarAttribute.HighSpeedCornering, 0.20)
                ],
            (MinisectorPhase.Apex, MinisectorSpeedClass.Low) =>
                [
                    (CarAttribute.LowSpeedCornering, 0.70),
                    (CarAttribute.TurnInResponse, 0.15),
                    (CarAttribute.EntryStability, 0.15)
                ],
            (MinisectorPhase.Apex, MinisectorSpeedClass.Medium) =>
                [
                    (CarAttribute.MediumSpeedCornering, 0.70),
                    (CarAttribute.TurnInResponse, 0.10),
                    (CarAttribute.EntryStability, 0.10),
                    (CarAttribute.HighSpeedStability, 0.10)
                ],
            (MinisectorPhase.Apex, MinisectorSpeedClass.High) =>
                [
                    (CarAttribute.HighSpeedCornering, 0.55),
                    (CarAttribute.HighSpeedStability, 0.30),
                    (CarAttribute.EntryStability, 0.15)
                ],
            (MinisectorPhase.Exit, MinisectorSpeedClass.Low) =>
                BuildExitLowWeights(usesEnergyDeployment),
            (MinisectorPhase.Exit, MinisectorSpeedClass.Medium) =>
                [
                    (CarAttribute.Traction, 0.35),
                    (CarAttribute.MediumSpeedCornering, 0.25),
                    (CarAttribute.PowerOutput, 0.25),
                    (CarAttribute.DragEfficiency, 0.15)
                ],
            (MinisectorPhase.Exit, MinisectorSpeedClass.High) =>
                [
                    (CarAttribute.HighSpeedCornering, 0.25),
                    (CarAttribute.HighSpeedStability, 0.20),
                    (CarAttribute.PowerOutput, 0.30),
                    (CarAttribute.DragEfficiency, 0.25)
                ],
            (_, MinisectorSpeedClass.Low) =>
                BuildStraightWeights(usesEnergyDeployment, 0.96),
            (_, MinisectorSpeedClass.Medium) =>
                BuildStraightWeights(usesEnergyDeployment, 1.00),
            _ =>
                BuildStraightWeights(usesEnergyDeployment, 1.03)
        };

    private static IReadOnlyList<(CarAttribute Attribute, double Weight)> BuildExitLowWeights(bool usesEnergyDeployment)
    {
        if (usesEnergyDeployment)
        {
            return
            [
                (CarAttribute.Traction, 0.45),
                (CarAttribute.LowSpeedCornering, 0.20),
                (CarAttribute.PowerOutput, 0.20),
                (CarAttribute.TurnInResponse, 0.05),
                (CarAttribute.EnergyDeployment, 0.10)
            ];
        }

        return
        [
            (CarAttribute.Traction, 0.45),
            (CarAttribute.LowSpeedCornering, 0.20),
            (CarAttribute.PowerOutput, 0.30),
            (CarAttribute.TurnInResponse, 0.05)
        ];
    }

    private static IReadOnlyList<(CarAttribute Attribute, double Weight)> BuildStraightWeights(
        bool usesEnergyDeployment,
        double speedBias)
    {
        if (usesEnergyDeployment)
        {
            return
            [
                (CarAttribute.PowerOutput, 0.50 * speedBias),
                (CarAttribute.DragEfficiency, 0.35 * speedBias),
                (CarAttribute.EnergyDeployment, 0.15 * speedBias)
            ];
        }

        return
        [
            (CarAttribute.PowerOutput, 0.65 * speedBias),
            (CarAttribute.DragEfficiency, 0.35 * speedBias)
        ];
    }

    private static double GetCar(CarSnapshot snapshot, CarAttribute attribute) =>
        snapshot.Attributes.TryGetValue(attribute, out var value) ? value : 50;

    private static double Scale(CarSnapshot snapshot, CarAttribute attribute, double min, double max) =>
        Scale(GetCar(snapshot, attribute), min, max);

    private static double Scale(double value, double min, double max) =>
        min + ((Math.Clamp(value, 1d, 99d) - 1d) / 98d * (max - min));

    private static string FormatAttributeName(CarAttribute attr) => attr switch
    {
        CarAttribute.EntryStability => "Entry Stability",
        CarAttribute.TurnInResponse => "Turn-In Response",
        CarAttribute.LowSpeedCornering => "Low-Speed Cornering",
        CarAttribute.MediumSpeedCornering => "Medium-Speed Cornering",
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

    private sealed record DriverShellAggregation(
        SimulationEntrant FinalEntrant,
        IReadOnlyList<DriverMinisectorExecutionResult> Results);
}
