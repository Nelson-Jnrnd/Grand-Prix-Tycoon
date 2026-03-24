using GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;
using GrandPrixTycoon.Application.Game.RaceWeekend.Weather;
using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.Management.Car;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

public sealed class RaceWeekendSimulationBridge : IRaceWeekendSimulationBridge
{
    private readonly IDriverSimulationPipeline _driverSimulationPipeline;
    private readonly SessionWeatherTrackStateProjector _weatherTrackStateProjector;

    public RaceWeekendSimulationBridge()
        : this(new DriverSimulationPipeline(), new SessionWeatherTrackStateProjector())
    {
    }

    public RaceWeekendSimulationBridge(IDriverSimulationPipeline driverSimulationPipeline)
        : this(driverSimulationPipeline, new SessionWeatherTrackStateProjector())
    {
    }

    public RaceWeekendSimulationBridge(
        IDriverSimulationPipeline driverSimulationPipeline,
        SessionWeatherTrackStateProjector weatherTrackStateProjector)
    {
        _driverSimulationPipeline = driverSimulationPipeline ?? throw new ArgumentNullException(nameof(driverSimulationPipeline));
        _weatherTrackStateProjector = weatherTrackStateProjector ?? throw new ArgumentNullException(nameof(weatherTrackStateProjector));
    }

    public SimulationBridgeResult Build(RaceWeekendSimulationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var qualifyingProjectedField = context.Entrants
            .Select(entrant => ProjectEntrantForSession(
                context,
                baselineEntrant: entrant,
                carryoverEntrant: entrant,
                carryoverSummary: null,
                SessionType.Qualifying,
                SessionDrivingMode.Qualifying,
                "Qualifying"))
            .ToList();
        var qualifyingContext = context with { Entrants = qualifyingProjectedField };
        var qualifyingAggregations = qualifyingProjectedField.ToDictionary(
            Step8SessionProjectionModel.BuildEntrantKey,
            entrant => ExecuteDriverModel(
                qualifyingContext,
                entrant,
                SessionType.Qualifying,
                sessionSequence: 1),
            StringComparer.Ordinal);
        var qualifyingCarryover = qualifyingAggregations.ToDictionary(
            pair => pair.Key,
            pair => Step8SessionProjectionModel.BuildCarryoverSummary(pair.Value.FinalEntrant, pair.Value.SessionSummary),
            StringComparer.Ordinal);
        var raceProjectedField = context.Entrants
            .Select(entrant =>
            {
                var entrantKey = Step8SessionProjectionModel.BuildEntrantKey(entrant);
                return ProjectEntrantForSession(
                    context,
                    baselineEntrant: entrant,
                    carryoverEntrant: qualifyingAggregations[entrantKey].FinalEntrant,
                    carryoverSummary: qualifyingCarryover[entrantKey],
                    SessionType.FeatureRace,
                    SessionDrivingMode.Race,
                    "Race");
            })
            .ToList();
        var raceContext = context with { Entrants = raceProjectedField };
        var raceAggregations = raceProjectedField.ToDictionary(
            Step8SessionProjectionModel.BuildEntrantKey,
            entrant => ExecuteDriverModel(
                raceContext,
                entrant,
                SessionType.FeatureRace,
                sessionSequence: 2),
            StringComparer.Ordinal);
        var entrants = context.Entrants
            .Select(entrant =>
            {
                var entrantKey = Step8SessionProjectionModel.BuildEntrantKey(entrant);
                return BuildEntrantProfile(
                    context,
                    qualifyingAggregations[entrantKey],
                    raceAggregations[entrantKey]);
            })
            .ToList();

        return new SimulationBridgeResult(
            context.SeriesSlug,
            context.SeriesProfile,
            context.TrackProfile,
            entrants);
    }

    private EntrantEventPerformanceProfile BuildEntrantProfile(
        RaceWeekendSimulationContext context,
        DriverShellAggregation qualifyingAggregation,
        DriverShellAggregation raceAggregation)
    {
        var weekendCarryover = DriverMentalLifecycleCoordinator.CommitWeekendBoundary(
            raceAggregation.FinalEntrant,
            [qualifyingAggregation.SessionSummary, raceAggregation.SessionSummary]);
        var finalEntrant = weekendCarryover.UpdatedEntrant;

        var qualifyingPerformance = BuildEffectivePerformance(context, qualifyingAggregation);
        var effectivePerformance = BuildEffectivePerformance(context, raceAggregation);

        var qualifyingSetupExtraction = BuildSetupExtraction(context.SeriesProfile, qualifyingAggregation);
        var setupExtraction = BuildSetupExtraction(context.SeriesProfile, raceAggregation);
        var consistencyRetention = BuildConsistencyRetention(context.SeriesProfile, raceAggregation);
        var racePaceRetention = BuildRacePaceRetention(context, raceAggregation);
        var reliabilityBuffer = BuildReliabilityBuffer(context.SeriesProfile, raceAggregation);
        var trackTireStress = context.TrackProfile.Minisectors.Sum(x => x.Weight * x.TireStress);
        var trackReliabilityStress = context.TrackProfile.Minisectors.Sum(x => x.Weight * x.ReliabilityStress);

        var qualifyingDemandScore = BuildDemandScore(context, qualifyingPerformance);
        var baseDemandScore = BuildDemandScore(context, effectivePerformance);

        var qualifyingPace = qualifyingDemandScore * qualifyingSetupExtraction;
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
            finalEntrant,
            modifiers,
            trackTireStress,
            trackReliabilityStress);

        return new EntrantEventPerformanceProfile(
            finalEntrant,
            finalEntrant.CarSnapshot.Attributes,
            effectivePerformance,
            modifiers,
            sessionPace,
            explanation);
    }

    private SimulationEntrant ProjectEntrantForSession(
        RaceWeekendSimulationContext context,
        SimulationEntrant baselineEntrant,
        SimulationEntrant carryoverEntrant,
        Step8SessionCarryoverSummary? carryoverSummary,
        SessionType sessionType,
        SessionDrivingMode drivingMode,
        string sessionName)
    {
        var baselineFoundation = baselineEntrant.DriverFoundation;
        var baselineRefs = baselineFoundation.ExternalContextRefs;
        var carryoverDriver = carryoverEntrant.DriverFoundation.Driver;
        var projectedWeatherTrackState = _weatherTrackStateProjector.Project(
            baselineRefs.WeatherTrackState,
            context.WeekendWeatherTruth,
            sessionType);
        var projectedSetupState = ProjectSetupBalanceState(
            baselineRefs.SetupBalanceState,
            carryoverSummary,
            sessionType);
        var projectedVehicleState = ProjectVehiclePerformanceState(
            baselineRefs.VehiclePerformanceState,
            carryoverSummary);
        var projectedDrivingIntent = ProjectDrivingIntentContext(
            baselineRefs.DrivingIntentContext,
            carryoverDriver.DynamicState,
            carryoverSummary,
            sessionType);
        var projectedFoundation = new DriverSimulationFoundation(
            baselineFoundation.Driver with
            {
                DynamicState = carryoverDriver.DynamicState,
                RelationshipState = carryoverDriver.RelationshipState
            },
            baselineFoundation.PlayerBeliefState,
            baselineFoundation.TireState,
            baselineRefs with
            {
                VehiclePerformanceState = projectedVehicleState,
                SetupBalanceState = projectedSetupState,
                WeatherTrackState = projectedWeatherTrackState,
                SessionContext = baselineRefs.SessionContext with
                {
                    DrivingMode = drivingMode,
                    SessionName = sessionName
                },
                DrivingIntentContext = projectedDrivingIntent
            });

        return baselineEntrant.WithDriverFoundation(projectedFoundation);
    }

    private DriverShellAggregation ExecuteDriverModel(
        RaceWeekendSimulationContext context,
        SimulationEntrant entrant,
        SessionType sessionType,
        int sessionSequence)
    {
        var currentEntrant = entrant;
        var results = new List<DriverMinisectorExecutionResult>();
        var sessionSeed = StableRandom.Seed(context.BaseSeed, sessionType);
        var raceStateOwner = new Step8SessionRaceStateOwner(context, sessionType, entrant);
        var lifecycleCoordinator = new DriverMentalLifecycleCoordinator(
            entrant.DriverFoundation.ExternalContextRefs.SessionContext.SessionName,
            entrant.DriverFoundation.ExternalContextRefs.SessionContext.DrivingMode,
            sessionSequence);

        for (var index = 0; index < context.TrackProfile.Minisectors.Count; index++)
        {
            var minisector = context.TrackProfile.Minisectors[index];
            var stepContext = raceStateOwner.BuildStepContext(currentEntrant, minisector, index);
            var isFinalMinisector = index == context.TrackProfile.Minisectors.Count - 1;
            var cadenceContext = lifecycleCoordinator.BuildMinisectorCadenceContext(
                stepContext.LapContext,
                index,
                isFinalMinisector,
                isSessionBoundary: isFinalMinisector);
            var request = new DriverMinisectorExecutionRequest(
                currentEntrant,
                context.SeriesProfile,
                minisector,
                stepContext.LapContext,
                index,
                sessionSeed,
                Math.Max(50d, minisector.Weight * DriverSimulationPlaceholderDefaults.EstimatedLapLengthMeters),
                Math.Max(1d, minisector.Weight * DriverSimulationPlaceholderDefaults.EstimatedLapTimeSeconds),
                stepContext.RequestedTriggerType,
                stepContext.EventContext,
                cadenceContext);

            var result = lifecycleCoordinator.CaptureMinisectorResult(
                _driverSimulationPipeline.ExecuteMinisector(request));
            results.Add(result);
            currentEntrant = result.UpdatedEntrant;
            raceStateOwner.ApplyResult(result);
        }

        var lapCommit = lifecycleCoordinator.CommitLapBoundary(currentEntrant, lapNumber: 1);
        currentEntrant = lapCommit.UpdatedEntrant;
        results[^1] = results[^1] with { LapMentalSummary = lapCommit.LapSummary };

        var sessionCommit = lifecycleCoordinator.CommitSessionBoundary(currentEntrant);
        currentEntrant = sessionCommit.UpdatedEntrant;
        results[^1] = results[^1] with { SessionMentalSummary = sessionCommit.SessionSummary };

        return new DriverShellAggregation(
            currentEntrant,
            results,
            sessionCommit.SessionSummary ?? lifecycleCoordinator.BuildSessionSummary());
    }

    private static MinisectorPerformanceProfile BuildEffectivePerformance(
        RaceWeekendSimulationContext context,
        DriverShellAggregation shellAggregation) =>
        new(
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

    private static double BuildDemandScore(
        RaceWeekendSimulationContext context,
        MinisectorPerformanceProfile effectivePerformance) =>
        context.TrackProfile.Minisectors.Sum(
            minisector => effectivePerformance.Resolve(minisector.Phase, minisector.SpeedClass) * minisector.Weight);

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

        return matching.Sum(x => x.ImmediateConsequenceOutput.AdjustedActivePhaseExecutionQuality * x.Minisector.Weight) / totalWeight;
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

    private static IReadOnlyDictionary<string, int> BuildSyntheticRaceOrder(
        RaceWeekendSimulationContext context,
        SessionType sessionType)
    {
        var ordered = context.Entrants
            .OrderByDescending(x => BuildSessionProjectionScore(x, sessionType))
            .ThenBy(x => x.DriverName, StringComparer.Ordinal)
            .ToList();

        return ordered
            .Select((entrant, index) => new { Key = BuildEntrantKey(entrant), Position = index + 1 })
            .ToDictionary(x => x.Key, x => x.Position, StringComparer.Ordinal);
    }

    private static double ResolveTrafficDensity(
        RaceWeekendSimulationContext context,
        SessionType sessionType,
        SimulationEntrant entrant,
        int minisectorIndex)
    {
        var fieldDensity = Math.Clamp((context.Entrants.Count - 1) / 18d, 0d, 1d);
        var sessionBias = sessionType == SessionType.FeatureRace ? 0.18d : 0.08d;
        var phaseBias = context.TrackProfile.Minisectors[minisectorIndex].Phase switch
        {
            MinisectorPhase.Entry => 0.06d,
            MinisectorPhase.Apex => 0.08d,
            MinisectorPhase.Exit => 0.04d,
            _ => 0.02d
        };
        var localNoise = StableRandom.Range(0d, 0.12d, context.BaseSeed, sessionType, entrant.DriverPageId, minisectorIndex, "traffic");
        return Math.Clamp(fieldDensity + sessionBias + phaseBias + localNoise, 0d, 0.95d);
    }

    private static DriverEventTriggerType ResolveRequestedTriggerType(
        RaceWeekendSimulationContext context,
        SimulationEntrant entrant,
        SessionType sessionType,
        MinisectorDefinition minisector,
        LapContext lapContext,
        int minisectorIndex,
        IReadOnlyDictionary<string, int> raceOrder)
    {
        if (lapContext.IsStartLap && minisectorIndex == 0)
        {
            return DriverEventTriggerType.StartSequence;
        }

        if (lapContext.IsRestartLap && minisectorIndex == 0)
        {
            return DriverEventTriggerType.RestartSequence;
        }

        var issueState = entrant.DriverFoundation.ExternalContextRefs.VehiclePerformanceState;
        if (issueState.HasActiveIssue && issueState.IssueSeverity >= 0.42d)
        {
            return DriverEventTriggerType.IssueManagement;
        }

        var entrantKey = BuildEntrantKey(entrant);
        var position = raceOrder.GetValueOrDefault(entrantKey, context.Entrants.Count);
        var score = BuildSessionProjectionScore(entrant, sessionType);
        var front = context.Entrants
            .Where(x => raceOrder.GetValueOrDefault(BuildEntrantKey(x), int.MaxValue) < position)
            .OrderByDescending(x => BuildSessionProjectionScore(x, sessionType))
            .FirstOrDefault();
        var back = context.Entrants
            .Where(x => raceOrder.GetValueOrDefault(BuildEntrantKey(x), int.MaxValue) > position)
            .OrderBy(x => BuildSessionProjectionScore(x, sessionType))
            .FirstOrDefault();
        var frontScore = front is null ? score + 6d : BuildSessionProjectionScore(front, sessionType);
        var backScore = back is null ? score - 6d : BuildSessionProjectionScore(back, sessionType);
        var attackWindow = minisector.Phase is MinisectorPhase.Exit or MinisectorPhase.Straight &&
                           (score >= frontScore - 1.8d);
        var defenseWindow = minisector.Phase is MinisectorPhase.Entry or MinisectorPhase.Apex &&
                            (backScore >= score - 1.2d);
        var trafficWindow = lapContext.TrafficDensity >= 0.28d &&
                            minisector.Phase != MinisectorPhase.Straight;

        if (attackWindow)
        {
            return DriverEventTriggerType.OvertakeAttempt;
        }

        if (defenseWindow)
        {
            return DriverEventTriggerType.DefenseResponse;
        }

        return trafficWindow
            ? DriverEventTriggerType.TrafficInteraction
            : DriverEventTriggerType.None;
    }

    private static RacecraftEventContext BuildSyntheticRacecraftEventContext(
        RaceWeekendSimulationContext context,
        SimulationEntrant entrant,
        SessionType sessionType,
        MinisectorDefinition minisector,
        LapContext lapContext,
        int minisectorIndex,
        IReadOnlyDictionary<string, int> raceOrder,
        DriverEventTriggerType triggerType)
    {
        var entrantKey = BuildEntrantKey(entrant);
        var position = raceOrder.GetValueOrDefault(entrantKey, context.Entrants.Count);
        var actorScore = BuildSessionProjectionScore(entrant, sessionType);
        var front = context.Entrants
            .Where(x => BuildEntrantKey(x) != entrantKey && raceOrder.GetValueOrDefault(BuildEntrantKey(x), int.MaxValue) == position - 1)
            .FirstOrDefault();
        var back = context.Entrants
            .Where(x => BuildEntrantKey(x) != entrantKey && raceOrder.GetValueOrDefault(BuildEntrantKey(x), int.MaxValue) == position + 1)
            .FirstOrDefault();
        var opponent = triggerType == DriverEventTriggerType.DefenseResponse ? back ?? front : front ?? back;
        var opponentScore = opponent is null ? actorScore - 2d : BuildSessionProjectionScore(opponent, sessionType);
        var relativePaceDelta = Math.Clamp((actorScore - opponentScore) / 8d, -1d, 1d);
        var gapBase = 0.38d + (Math.Abs(relativePaceDelta) * 0.36d);
        var gapNoise = StableRandom.Range(0d, 0.32d, context.BaseSeed, sessionType, entrant.DriverPageId, minisectorIndex, triggerType, "gap");
        var gapSeconds = Math.Clamp(gapBase + gapNoise, 0.18d, 1.40d);
        var overlap = Math.Clamp(
            0.18d +
            (Math.Max(0d, 0.75d - gapSeconds) * 0.68d) +
            (Math.Max(0d, relativePaceDelta) * 0.20d) +
            (minisector.Phase == MinisectorPhase.Entry ? 0.10d : 0d),
            0d,
            1d);
        var sideBySide = overlap >= 0.58d;
        var visibilityCompromised = entrant.DriverFoundation.ExternalContextRefs.WeatherTrackState.VisibilityFraction < 0.86d;
        var congestionSeverity = Math.Clamp(
            lapContext.TrafficDensity * 0.65d +
            (context.Entrants.Count >= 12 ? 0.10d : 0d) +
            StableRandom.Range(0d, 0.10d, context.BaseSeed, entrant.DriverPageId, minisectorIndex, "congestion"),
            0d,
            1d);
        var dirtyAirSeverity = Math.Clamp(
            (minisector.Phase == MinisectorPhase.Straight ? 0.08d : 0.24d) +
            (Math.Max(0d, 0.9d - gapSeconds) * 0.42d),
            0d,
            1d);
        var slipstreamAssist = minisector.Phase == MinisectorPhase.Straight
            ? Math.Clamp(0.18d + (Math.Max(0d, 1.2d - gapSeconds) * 0.30d), 0d, 0.9d)
            : 0d;
        var linePressure = Math.Clamp(
            (sideBySide ? 0.34d : 0.12d) +
            (minisector.Phase == MinisectorPhase.Entry ? 0.22d : 0.10d) +
            (minisector.SpeedClass == MinisectorSpeedClass.High ? 0.16d : 0.08d),
            0d,
            1d);
        var offLineSeverity = Math.Clamp(
            (sideBySide ? 0.24d : 0.08d) +
            (visibilityCompromised ? 0.10d : 0d) +
            (entrant.DriverFoundation.ExternalContextRefs.WeatherTrackState.SurfaceWetnessFraction * 0.24d),
            0d,
            1d);
        var opponentIssueState = opponent?.DriverFoundation.ExternalContextRefs.VehiclePerformanceState;
        var raceOrderContext = new RaceOrderContext(
            ActorPosition: position,
            OpponentPosition: opponent is null ? position : raceOrder.GetValueOrDefault(BuildEntrantKey(opponent), position),
            GapToOpponentSeconds: gapSeconds,
            GapFrontSeconds: front is null ? 2.5d : gapSeconds,
            GapBackSeconds: back is null ? 2.5d : Math.Clamp(gapSeconds + 0.16d, 0.18d, 2.2d),
            SameLapBattle: true,
            BlueFlagContext: false,
            SafetyCarOrRestartContext: lapContext.IsRestartLap,
            DrsOrEquivalentAssistAvailable: sessionType == SessionType.FeatureRace && minisector.Phase == MinisectorPhase.Straight);
        var localBattleContext = new LocalBattleContext(
            RelativePaceDelta: relativePaceDelta,
            OverlapFraction: overlap,
            ApproachDeltaSpeedKph: Math.Clamp((relativePaceDelta * 12d) + (slipstreamAssist * 7d), -8d, 18d),
            DirtyAirSeverity: dirtyAirSeverity,
            SlipstreamAssistFactor: slipstreamAssist,
            LineCommitmentPressure: linePressure,
            OffLineRequirementSeverity: offLineSeverity,
            CongestionSeverity: congestionSeverity,
            OpponentAttackQuality: NormalizeProjectionScore(opponentScore + 1.0d),
            OpponentDefenseQuality: NormalizeProjectionScore(opponentScore + 0.4d),
            OpponentStabilityQuality: NormalizeProjectionScore(opponentScore),
            OpponentIssuePressure: opponentIssueState?.IssueSeverity ?? 0d,
            SideBySideState: sideBySide,
            BrakingZoneOpportunity: minisector.Phase == MinisectorPhase.Entry,
            TractionZoneOpportunity: minisector.Phase is MinisectorPhase.Exit or MinisectorPhase.Straight,
            VisibilityCompromised: visibilityCompromised);
        var actorIssueContext = BuildIssueManagementContext(entrant.DriverFoundation);
        var opponentIssueContext = BuildIssueManagementContext(opponent?.DriverFoundation);

        return new RacecraftEventContext(
            EventType: MapEventType(triggerType),
            TriggerPoint: ResolveTriggerPoint(triggerType, minisector, lapContext),
            DriverEventTriggerType: triggerType,
            IsAuthorized: true,
            RaceOrderContext: raceOrderContext,
            LocalBattleContext: localBattleContext,
            ActorIssueManagementContext: actorIssueContext,
            OpponentIssueManagementContext: opponentIssueContext,
            ContinuityContext: new RacecraftContinuityContext(
                ContestedOrderPersists: sideBySide,
                OngoingAttackWindow: triggerType is DriverEventTriggerType.OvertakeAttempt or DriverEventTriggerType.StartSequence or DriverEventTriggerType.RestartSequence,
                OngoingDefenseWindow: triggerType == DriverEventTriggerType.DefenseResponse,
                SideBySideCarryover: sideBySide,
                BattleIntensityCarryover: overlap * 0.50d,
                TrafficPressureCarryover: congestionSeverity * 0.60d,
                IssueManagementPressureCarryover: actorIssueContext.IssueSeverity * 0.70d,
                OpponentLockStrength: overlap * 0.45d,
                ConsecutiveBattleSamples: sideBySide ? 2 : 0,
                ConsecutiveTrafficSamples: congestionSeverity >= 0.28d ? 2 : 0));
    }

    private static CarIssueManagementContext BuildIssueManagementContext(DriverSimulationFoundation? foundation)
    {
        if (foundation is null)
        {
            return new CarIssueManagementContext(false, 0d, 1d, 0d, 0d, 0d, 0d);
        }

        var vehicleState = foundation.ExternalContextRefs.VehiclePerformanceState;
        var conservatism = Math.Clamp(foundation.ExternalContextRefs.DrivingIntentContext.IssueManagementConservatism, 0d, 1d);
        var severity = vehicleState.HasActiveIssue ? Math.Clamp(vehicleState.IssueSeverity, 0d, 1d) : 0d;
        return new CarIssueManagementContext(
            ActiveIssueManagement: vehicleState.HasActiveIssue,
            IssueSeverity: severity,
            AllowedRiskBudgetFraction: Math.Clamp(1d - (severity * 0.60d) - (conservatism * 0.20d), 0.12d, 1d),
            RequiredConservatismFraction: Math.Clamp((severity * 0.55d) + (conservatism * 0.30d), 0d, 1d),
            PowerLimitationFraction: severity * 0.30d,
            BrakingLimitationFraction: severity * 0.34d,
            StabilityPenaltyFraction: severity * 0.28d);
    }

    private static RacecraftEventType MapEventType(DriverEventTriggerType triggerType) =>
        triggerType switch
        {
            DriverEventTriggerType.OvertakeAttempt => RacecraftEventType.OvertakeAttempt,
            DriverEventTriggerType.DefenseResponse => RacecraftEventType.DefensiveResponse,
            DriverEventTriggerType.StartSequence => RacecraftEventType.StartLaunch,
            DriverEventTriggerType.RestartSequence => RacecraftEventType.RestartLaunch,
            DriverEventTriggerType.IssueManagement => RacecraftEventType.IssueManagementIntervention,
            _ => RacecraftEventType.TrafficInteraction
        };

    private static RacecraftEventTriggerPoint ResolveTriggerPoint(
        DriverEventTriggerType triggerType,
        MinisectorDefinition minisector,
        LapContext lapContext) =>
        triggerType switch
        {
            DriverEventTriggerType.StartSequence => RacecraftEventTriggerPoint.StartPhase,
            DriverEventTriggerType.RestartSequence => RacecraftEventTriggerPoint.RestartPhase,
            DriverEventTriggerType.IssueManagement => RacecraftEventTriggerPoint.IssueTriggered,
            DriverEventTriggerType.OvertakeAttempt when minisector.Phase == MinisectorPhase.Entry => RacecraftEventTriggerPoint.InMinisectorWindow,
            DriverEventTriggerType.DefenseResponse when minisector.Phase == MinisectorPhase.Entry => RacecraftEventTriggerPoint.InMinisectorWindow,
            _ => RacecraftEventTriggerPoint.PreMinisector
        };

    private static double BuildSessionProjectionScore(SimulationEntrant entrant, SessionType sessionType) =>
        Step8SessionProjectionModel.BuildSessionProjectionScore(entrant, sessionType);

    private static string BuildEntrantKey(SimulationEntrant entrant) =>
        Step8SessionProjectionModel.BuildEntrantKey(entrant);

    private static double NormalizeProjectionScore(double score) =>
        Step8SessionProjectionModel.NormalizeProjectionScore(score);

    private static SetupBalanceState ProjectSetupBalanceState(
        SetupBalanceState baselineState,
        Step8SessionCarryoverSummary? carryoverSummary,
        SessionType sessionType)
    {
        if (carryoverSummary is null)
        {
            return baselineState;
        }

        var confidenceShift = carryoverSummary.SetupConfidence - 0.5d;
        var mismatchAmplifier = Math.Clamp(
            1d -
            (confidenceShift * (sessionType == SessionType.Qualifying ? 0.14d : 0.18d)) +
            (carryoverSummary.SetupBurden * 0.18d) +
            (carryoverSummary.IssueBurden * 0.10d),
            0.82d,
            1.20d);
        var offsetScale = Math.Clamp(
            1d +
            (confidenceShift * 0.14d) +
            (carryoverSummary.CompetitiveForm - 0.5d) * 0.06d -
            (carryoverSummary.SetupBurden * 0.10d),
            0.84d,
            1.18d);
        var projectedOffsets = baselineState.MinisectorOffsets?.ToDictionary(
            pair => pair.Key,
            pair => Math.Clamp(pair.Value * offsetScale, -3.5d, 3.5d));

        return baselineState with
        {
            GlobalExtraction = Math.Clamp(
                baselineState.GlobalExtraction +
                (confidenceShift * 0.08d) +
                ((carryoverSummary.CompetitiveForm - 0.5d) * 0.05d) -
                (carryoverSummary.IssueBurden * 0.03d),
                0.84d,
                1.12d),
            Consistency = Math.Clamp(
                baselineState.Consistency +
                (confidenceShift * 0.06d) +
                ((carryoverSummary.RecoveryReadiness - 0.5d) * 0.04d) -
                (carryoverSummary.BattleIntensity * 0.04d) -
                (carryoverSummary.IssueBurden * 0.05d),
                0.84d,
                1.10d),
            EntryBalanceMismatch = Math.Clamp(
                (baselineState.EntryBalanceMismatch * mismatchAmplifier) - (confidenceShift * 0.08d),
                -0.90d,
                0.90d),
            ApexBalanceMismatch = Math.Clamp(
                (baselineState.ApexBalanceMismatch * mismatchAmplifier) - (confidenceShift * 0.07d),
                -0.90d,
                0.90d),
            ExitBalanceMismatch = Math.Clamp(
                (baselineState.ExitBalanceMismatch * mismatchAmplifier) - (confidenceShift * 0.09d),
                -0.90d,
                0.90d),
            MinisectorOffsets = projectedOffsets
        };
    }

    private static VehiclePerformanceState ProjectVehiclePerformanceState(
        VehiclePerformanceState baselineState,
        Step8SessionCarryoverSummary? carryoverSummary)
    {
        if (carryoverSummary is null)
        {
            return baselineState;
        }

        var reliabilityDrag = (carryoverSummary.IssueBurden * 0.08d) + (carryoverSummary.BattleIntensity * 0.03d);
        var recoveryBonus = carryoverSummary.RecoveryReadiness * 0.03d;
        var lingeringIssueSeverity = Math.Max(
            baselineState.HasActiveIssue ? baselineState.IssueSeverity : 0d,
            Math.Clamp(
                (carryoverSummary.LingeringIssueSeverity * 0.75d) +
                (carryoverSummary.IssueBurden * 0.30d) -
                (carryoverSummary.RecoveryReadiness * 0.12d),
                0d,
                0.92d));

        return baselineState with
        {
            ReliabilityBuffer = Math.Clamp(
                baselineState.ReliabilityBuffer - reliabilityDrag + (recoveryBonus * 0.45d),
                0.68d,
                1.08d),
            DeratingResistance = Math.Clamp(
                baselineState.DeratingResistance - (reliabilityDrag * 0.90d) + (recoveryBonus * 0.40d),
                0.66d,
                1.05d),
            FailureResistance = Math.Clamp(
                baselineState.FailureResistance - (reliabilityDrag * 0.72d) + (recoveryBonus * 0.34d),
                0.64d,
                1.04d),
            HasActiveIssue = baselineState.HasActiveIssue || lingeringIssueSeverity >= 0.18d,
            IssueSeverity = lingeringIssueSeverity >= 0.10d ? lingeringIssueSeverity : 0d
        };
    }

    private static DriverDrivingIntentContext ProjectDrivingIntentContext(
        DriverDrivingIntentContext baselineIntent,
        DriverDynamicState dynamicState,
        Step8SessionCarryoverSummary? carryoverSummary,
        SessionType sessionType)
    {
        if (carryoverSummary is null)
        {
            return baselineIntent;
        }

        var confidence = NormalizeDriverState(dynamicState.ConfidenceState.ConfidenceLevel);
        var pressure = NormalizeDriverState(dynamicState.PressureState.PressureLoad);
        var form = NormalizeDriverState(dynamicState.FormState.FormLevel);
        var attackIntent = Math.Clamp(
            baselineIntent.AttackIntent +
            ((carryoverSummary.CompetitiveForm - 0.5d) * 0.18d) +
            ((carryoverSummary.SetupConfidence - 0.5d) * 0.16d) +
            ((confidence - 0.5d) * 0.10d) +
            ((form - 0.5d) * 0.08d) -
            (carryoverSummary.IssueBurden * 0.22d) -
            (pressure * 0.08d) +
            (sessionType == SessionType.Qualifying ? 0.03d : 0d),
            0.14d,
            0.90d);
        var preservationIntent = Math.Clamp(
            baselineIntent.PreservationIntent +
            (carryoverSummary.IssueBurden * 0.28d) +
            (carryoverSummary.BattleIntensity * 0.10d) +
            (pressure * 0.08d) -
            ((carryoverSummary.CompetitiveForm - 0.5d) * 0.10d),
            0.14d,
            0.92d);
        var riskLevel = Math.Clamp(
            baselineIntent.RiskLevel +
            ((carryoverSummary.CompetitiveForm - 0.5d) * 0.16d) +
            ((carryoverSummary.SetupConfidence - 0.5d) * 0.10d) +
            ((carryoverSummary.WetAdaptationSuccess - 0.5d) * 0.06d) -
            (carryoverSummary.IssueBurden * 0.24d) -
            (pressure * 0.12d),
            0.10d,
            0.88d);
        var conservatism = Math.Clamp(
            baselineIntent.IssueManagementConservatism +
            (carryoverSummary.IssueBurden * 0.30d) +
            (pressure * 0.08d) -
            ((carryoverSummary.RecoveryReadiness - 0.5d) * 0.08d),
            0.12d,
            0.96d);

        return baselineIntent with
        {
            AttackIntent = attackIntent,
            PreservationIntent = preservationIntent,
            RiskLevel = riskLevel,
            IssueManagementConservatism = conservatism
        };
    }

    private static double NormalizeDriverState(double value) =>
        Math.Clamp((Math.Clamp(value, 1d, 99d) - 1d) / 98d, 0d, 1d);

    private sealed record DriverShellAggregation(
        SimulationEntrant FinalEntrant,
        IReadOnlyList<DriverMinisectorExecutionResult> Results,
        SessionMentalSummary SessionSummary);
}
