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
    private readonly BridgeProjectionTuning _tuning;

    public RaceWeekendSimulationBridge()
        : this(new DriverSimulationPipeline(), new SessionWeatherTrackStateProjector(), Step8DriverModelTuningDefaults.Current)
    {
    }

    public RaceWeekendSimulationBridge(IDriverSimulationPipeline driverSimulationPipeline)
        : this(driverSimulationPipeline, new SessionWeatherTrackStateProjector(), Step8DriverModelTuningDefaults.Current)
    {
    }

    public RaceWeekendSimulationBridge(
        IDriverSimulationPipeline driverSimulationPipeline,
        SessionWeatherTrackStateProjector weatherTrackStateProjector)
        : this(driverSimulationPipeline, weatherTrackStateProjector, Step8DriverModelTuningDefaults.Current)
    {
    }

    internal RaceWeekendSimulationBridge(
        IDriverSimulationPipeline driverSimulationPipeline,
        SessionWeatherTrackStateProjector weatherTrackStateProjector,
        Step8DriverModelTuning tuning)
    {
        _driverSimulationPipeline = driverSimulationPipeline ?? throw new ArgumentNullException(nameof(driverSimulationPipeline));
        _weatherTrackStateProjector = weatherTrackStateProjector ?? throw new ArgumentNullException(nameof(weatherTrackStateProjector));
        _tuning = (tuning ?? throw new ArgumentNullException(nameof(tuning))).BridgeProjection;
    }

    public SimulationBridgeResult Build(RaceWeekendSimulationContext context) =>
        BuildInternal(context).PublicResult;

    internal Step8BridgeBuildArtifact BuildInternal(RaceWeekendSimulationContext context)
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
        var qualifyingFieldSnapshot = Step8SessionProjectionModel.BuildFieldSnapshot(
            qualifyingProjectedField,
            SessionType.Qualifying);
        var qualifyingAggregations = qualifyingProjectedField.ToDictionary(
            Step8SessionProjectionModel.BuildEntrantKey,
            entrant => ExecuteDriverModel(
                qualifyingContext,
                entrant,
                SessionType.Qualifying,
                sessionSequence: 1,
                qualifyingFieldSnapshot),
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
        var raceFieldSnapshot = Step8SessionProjectionModel.BuildFieldSnapshot(
            raceProjectedField,
            SessionType.FeatureRace,
            qualifyingCarryover);
        var raceAggregations = raceProjectedField.ToDictionary(
            Step8SessionProjectionModel.BuildEntrantKey,
            entrant => ExecuteDriverModel(
                raceContext,
                entrant,
                SessionType.FeatureRace,
                sessionSequence: 2,
                raceFieldSnapshot),
            StringComparer.Ordinal);
        var raceCarryover = raceAggregations.ToDictionary(
            pair => pair.Key,
            pair => Step8SessionProjectionModel.BuildCarryoverSummary(pair.Value.FinalEntrant, pair.Value.SessionSummary),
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
        var publicResult = new SimulationBridgeResult(
            context.SeriesSlug,
            context.SeriesProfile,
            context.TrackProfile,
            entrants);

        return new Step8BridgeBuildArtifact(
            publicResult,
            new Step8BridgeSessionDiagnostics(
                SessionType.Qualifying,
                qualifyingFieldSnapshot,
                qualifyingAggregations.ToDictionary(
                    pair => pair.Key,
                    pair => pair.Value.OwnerDiagnostics,
                    StringComparer.Ordinal),
                qualifyingCarryover,
                qualifyingAggregations.ToDictionary(
                    pair => pair.Key,
                    pair => BuildEntrantSessionDiagnostics(pair.Key, pair.Value, SessionType.Qualifying),
                    StringComparer.Ordinal)),
            new Step8BridgeSessionDiagnostics(
                SessionType.FeatureRace,
                raceFieldSnapshot,
                raceAggregations.ToDictionary(
                    pair => pair.Key,
                    pair => pair.Value.OwnerDiagnostics,
                    StringComparer.Ordinal),
                raceCarryover,
                raceAggregations.ToDictionary(
                    pair => pair.Key,
                    pair => BuildEntrantSessionDiagnostics(pair.Key, pair.Value, SessionType.FeatureRace),
                    StringComparer.Ordinal)));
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
            baselineFoundation.BeliefEstimateState,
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
        int sessionSequence,
        Step8FieldSnapshot fieldSnapshot)
    {
        var currentEntrant = entrant;
        var results = new List<DriverMinisectorExecutionResult>();
        var sessionSeed = StableRandom.Seed(context.BaseSeed, sessionType);
        var raceStateOwner = new Step8SessionRaceStateOwner(context, sessionType, entrant, fieldSnapshot);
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
                Math.Max(50d, minisector.Weight * _tuning.EstimatedLapLengthMeters),
                Math.Max(1d, minisector.Weight * _tuning.EstimatedLapTimeSeconds),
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
            sessionCommit.SessionSummary ?? lifecycleCoordinator.BuildSessionSummary(),
            raceStateOwner.BuildDiagnostics());
    }

    private MinisectorPerformanceProfile BuildEffectivePerformance(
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

    private double BuildScore(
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

    private double BuildSetupExtraction(
        SeriesSimulationProfile seriesProfile,
        DriverShellAggregation shellAggregation)
    {
        var setupWindow = Scale(shellAggregation.FinalEntrant.CarSnapshot, CarAttribute.SetupWindow, _tuning.SetupExtractionWindowMin, _tuning.SetupExtractionWindowMax);
        var shellSetupExtraction = WeightedAverage(shellAggregation.Results, x => x.BaselinePerformanceOutput.SetupExtraction, 1.0);
        var blended = 1.0 + ((setupWindow * shellSetupExtraction) - 1.0) * seriesProfile.SetupInfluence;
        return Math.Clamp(blended, _tuning.SetupExtractionMin, _tuning.SetupExtractionMax);
    }

    private double BuildConsistencyRetention(
        SeriesSimulationProfile seriesProfile,
        DriverShellAggregation shellAggregation)
    {
        var shellConsistency = WeightedAverage(shellAggregation.Results, x => x.BaselinePerformanceOutput.ConsistencyRetention, 1.0);
        var setupWindow = Scale(shellAggregation.FinalEntrant.CarSnapshot, CarAttribute.SetupWindow, _tuning.ConsistencyWindowMin, _tuning.ConsistencyWindowMax);
        var blended = 1.0 + (((shellConsistency * setupWindow) - 1.0) * seriesProfile.SetupInfluence);
        return Math.Clamp(blended, _tuning.ConsistencyMin, _tuning.ConsistencyMax);
    }

    private double BuildRacePaceRetention(
        RaceWeekendSimulationContext context,
        DriverShellAggregation shellAggregation)
    {
        var carRetention = Scale(shellAggregation.FinalEntrant.CarSnapshot, CarAttribute.TireManagement, _tuning.RacePaceRetentionCarMin, _tuning.RacePaceRetentionCarMax);
        var driverRetention = WeightedAverage(shellAggregation.Results, x => x.BaselinePerformanceOutput.TireRetentionFactor, 1.0);
        var trackTireStress = context.TrackProfile.Minisectors.Sum(x => x.Weight * x.TireStress);
        var stressPenalty = 1.0 - (trackTireStress * _tuning.RacePaceStressPenaltyWeight * context.SeriesProfile.TireInfluence);
        var blended = 1.0 + (((carRetention * driverRetention * stressPenalty) - 1.0)
            * context.SeriesProfile.TireInfluence);
        return Math.Clamp(blended, _tuning.RacePaceRetentionMin, _tuning.RacePaceRetentionMax);
    }

    private double BuildReliabilityBuffer(
        SeriesSimulationProfile seriesProfile,
        DriverShellAggregation shellAggregation)
    {
        var carReliability = Scale(
            (shellAggregation.FinalEntrant.CarSnapshot.ReliabilityRating +
             GetCar(shellAggregation.FinalEntrant.CarSnapshot, CarAttribute.Reliability)) / 2.0,
            _tuning.ReliabilityCarMin,
            _tuning.ReliabilityCarMax);

        var shellReliability = WeightedAverage(shellAggregation.Results, x => x.BaselinePerformanceOutput.ReliabilityBuffer, 1.0);
        var blended = 1.0 + (((carReliability * shellReliability) - 1.0) * seriesProfile.ReliabilityInfluence);
        return Math.Clamp(blended, _tuning.ReliabilityMin, _tuning.ReliabilityMax);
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

    private EntrantPerformanceExplanation BuildExplanation(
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
            trackTireStress >= _tuning.ExplanationHighStressThreshold
                ? "This event puts visible stress on tire retention."
                : "Tire stress is moderate enough that raw pace matters more than retention.",
            trackReliabilityStress >= _tuning.ExplanationHighStressThreshold
                ? "Reliability stress is meaningful on this layout."
                : "Reliability pressure is present but not the main differentiator."
        };

        if (!context.SeriesProfile.UsesEnergyDeployment)
            modifierNotes.Add("Energy deployment is inactive in this series profile.");

        return new EntrantPerformanceExplanation(strengths, weaknesses, modifierNotes);
    }

    private double ResolveDriverModifier(double phaseExecutionQuality, MinisectorPhase phase) =>
        phase switch
        {
            MinisectorPhase.Entry => Scale(phaseExecutionQuality, _tuning.EntryDriverModifierMin, _tuning.EntryDriverModifierMax),
            MinisectorPhase.Apex => Scale(phaseExecutionQuality, _tuning.ApexDriverModifierMin, _tuning.ApexDriverModifierMax),
            MinisectorPhase.Exit => Scale(phaseExecutionQuality, _tuning.ExitDriverModifierMin, _tuning.ExitDriverModifierMax),
            _ => Scale(phaseExecutionQuality, _tuning.StraightDriverModifierMin, _tuning.StraightDriverModifierMax)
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

    private SetupBalanceState ProjectSetupBalanceState(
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
            (confidenceShift * (sessionType == SessionType.Qualifying ? _tuning.SetupCarryoverQualifyingConfidenceWeight : _tuning.SetupCarryoverRaceConfidenceWeight)) +
            (carryoverSummary.SetupBurden * _tuning.SetupCarryoverIssueWeight) +
            (carryoverSummary.IssueBurden * 0.10d),
            _tuning.SetupCarryoverMismatchMin,
            _tuning.SetupCarryoverMismatchMax);
        var offsetScale = Math.Clamp(
            1d +
            (confidenceShift * _tuning.SetupCarryoverOffsetConfidenceWeight) +
            (carryoverSummary.CompetitiveForm - 0.5d) * _tuning.SetupCarryoverOffsetCompetitiveFormWeight -
            (carryoverSummary.SetupBurden * _tuning.SetupCarryoverOffsetBurdenWeight),
            _tuning.SetupCarryoverOffsetMin,
            _tuning.SetupCarryoverOffsetMax);
        var projectedOffsets = baselineState.MinisectorOffsets?.ToDictionary(
            pair => pair.Key,
            pair => Math.Clamp(pair.Value * offsetScale, -3.5d, 3.5d));

        return baselineState with
        {
            GlobalExtraction = Math.Clamp(
                baselineState.GlobalExtraction +
                (confidenceShift * _tuning.SetupCarryoverGlobalConfidenceWeight) +
                ((carryoverSummary.CompetitiveForm - 0.5d) * _tuning.SetupCarryoverGlobalCompetitiveFormWeight) -
                (carryoverSummary.IssueBurden * _tuning.SetupCarryoverGlobalIssueWeight),
                _tuning.SetupCarryoverGlobalMin,
                _tuning.SetupCarryoverGlobalMax),
            Consistency = Math.Clamp(
                baselineState.Consistency +
                (confidenceShift * _tuning.SetupCarryoverConsistencyConfidenceWeight) +
                ((carryoverSummary.RecoveryReadiness - 0.5d) * _tuning.SetupCarryoverConsistencyRecoveryWeight) -
                (carryoverSummary.BattleIntensity * _tuning.SetupCarryoverConsistencyBattleWeight) -
                (carryoverSummary.IssueBurden * _tuning.SetupCarryoverConsistencyIssueWeight),
                _tuning.SetupCarryoverConsistencyMin,
                _tuning.SetupCarryoverConsistencyMax),
            EntryBalanceMismatch = Math.Clamp(
                (baselineState.EntryBalanceMismatch * mismatchAmplifier) - (confidenceShift * _tuning.SetupCarryoverEntryConfidenceWeight),
                -0.90d,
                0.90d),
            ApexBalanceMismatch = Math.Clamp(
                (baselineState.ApexBalanceMismatch * mismatchAmplifier) - (confidenceShift * _tuning.SetupCarryoverApexConfidenceWeight),
                -0.90d,
                0.90d),
            ExitBalanceMismatch = Math.Clamp(
                (baselineState.ExitBalanceMismatch * mismatchAmplifier) - (confidenceShift * _tuning.SetupCarryoverExitConfidenceWeight),
                -0.90d,
                0.90d),
            MinisectorOffsets = projectedOffsets
        };
    }

    private VehiclePerformanceState ProjectVehiclePerformanceState(
        VehiclePerformanceState baselineState,
        Step8SessionCarryoverSummary? carryoverSummary)
    {
        if (carryoverSummary is null)
        {
            return baselineState;
        }

        var reliabilityDrag = (carryoverSummary.IssueBurden * _tuning.VehicleCarryoverIssueWeight) + (carryoverSummary.BattleIntensity * _tuning.VehicleCarryoverBattleWeight);
        var recoveryBonus = carryoverSummary.RecoveryReadiness * _tuning.VehicleCarryoverRecoveryWeight;
        var lingeringIssueSeverity = Math.Max(
            baselineState.HasActiveIssue ? baselineState.IssueSeverity : 0d,
            Math.Clamp(
                (carryoverSummary.LingeringIssueSeverity * _tuning.VehicleCarryoverLingeringIssueWeight) +
                (carryoverSummary.IssueBurden * _tuning.VehicleCarryoverIssueBurdenSeverityWeight) -
                (carryoverSummary.RecoveryReadiness * _tuning.VehicleCarryoverRecoverySeverityWeight),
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
            HasActiveIssue = baselineState.HasActiveIssue || lingeringIssueSeverity >= _tuning.VehicleCarryoverActiveIssueThreshold,
            IssueSeverity = lingeringIssueSeverity >= 0.10d ? lingeringIssueSeverity : 0d
        };
    }

    private DriverDrivingIntentContext ProjectDrivingIntentContext(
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
            ((carryoverSummary.CompetitiveForm - 0.5d) * _tuning.IntentAttackCompetitiveFormWeight) +
            ((carryoverSummary.SetupConfidence - 0.5d) * _tuning.IntentAttackSetupConfidenceWeight) +
            ((confidence - 0.5d) * _tuning.IntentAttackConfidenceWeight) +
            ((form - 0.5d) * _tuning.IntentAttackFormWeight) -
            (carryoverSummary.IssueBurden * _tuning.IntentAttackIssueWeight) -
            (pressure * _tuning.IntentAttackPressureWeight) +
            (sessionType == SessionType.Qualifying ? 0.03d : 0d),
            _tuning.IntentAttackMin,
            _tuning.IntentAttackMax);
        var preservationIntent = Math.Clamp(
            baselineIntent.PreservationIntent +
            (carryoverSummary.IssueBurden * _tuning.IntentPreservationIssueWeight) +
            (carryoverSummary.BattleIntensity * _tuning.IntentPreservationBattleWeight) +
            (pressure * _tuning.IntentPreservationPressureWeight) -
            ((carryoverSummary.CompetitiveForm - 0.5d) * _tuning.IntentPreservationCompetitiveFormWeight),
            _tuning.IntentPreservationMin,
            _tuning.IntentPreservationMax);
        var riskLevel = Math.Clamp(
            baselineIntent.RiskLevel +
            ((carryoverSummary.CompetitiveForm - 0.5d) * _tuning.IntentRiskCompetitiveFormWeight) +
            ((carryoverSummary.SetupConfidence - 0.5d) * _tuning.IntentRiskSetupConfidenceWeight) +
            ((carryoverSummary.WetAdaptationSuccess - 0.5d) * _tuning.IntentRiskWetAdaptationWeight) -
            (carryoverSummary.IssueBurden * _tuning.IntentRiskIssueWeight) -
            (pressure * _tuning.IntentRiskPressureWeight),
            _tuning.IntentRiskMin,
            _tuning.IntentRiskMax);
        var conservatism = Math.Clamp(
            baselineIntent.IssueManagementConservatism +
            (carryoverSummary.IssueBurden * _tuning.IntentConservatismIssueWeight) +
            (pressure * _tuning.IntentConservatismPressureWeight) -
            ((carryoverSummary.RecoveryReadiness - 0.5d) * _tuning.IntentConservatismRecoveryWeight),
            _tuning.IntentConservatismMin,
            _tuning.IntentConservatismMax);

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

    private static Step8EntrantSessionDiagnostics BuildEntrantSessionDiagnostics(
        string entrantKey,
        DriverShellAggregation aggregation,
        SessionType sessionType)
    {
        var entrant = aggregation.FinalEntrant;
        return new Step8EntrantSessionDiagnostics(
            entrantKey,
            entrant.DriverPageId,
            entrant.DriverName,
            entrant.TeamId,
            entrant.TeamName,
            sessionType,
            aggregation.SessionSummary,
            aggregation.Results);
    }

    private sealed record DriverShellAggregation(
        SimulationEntrant FinalEntrant,
        IReadOnlyList<DriverMinisectorExecutionResult> Results,
        SessionMentalSummary SessionSummary,
        Step8SessionOwnerDiagnostics OwnerDiagnostics);
}
