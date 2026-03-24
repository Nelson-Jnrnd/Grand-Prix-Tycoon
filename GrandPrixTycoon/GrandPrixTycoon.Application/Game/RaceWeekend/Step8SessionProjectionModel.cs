using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.Management.Car;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

internal sealed record Step8CarryoverDiagnostics(
    double ConfidenceRead,
    double PressureRead,
    double FormRead,
    double AggregateAdaptationSignal,
    double AggregateExpectationSignal,
    double AggregateIssueSignal,
    double AggregateRecoverySignal,
    double BattleSampleRate,
    double TrafficSampleRate,
    double IssueSampleRate);

internal sealed record Step8SessionCarryoverSummary(
    string SessionName,
    SessionDrivingMode DrivingMode,
    double SetupConfidence,
    double SetupBurden,
    double LingeringIssueSeverity,
    double IssueBurden,
    double BattleIntensity,
    double WetAdaptationSuccess,
    double CompetitiveForm,
    double RecoveryReadiness,
    Step8CarryoverDiagnostics Diagnostics);

internal static class Step8SessionProjectionModel
{
    public static string BuildEntrantKey(SimulationEntrant entrant) =>
        entrant.DriverPageId?.ToString() ?? $"{entrant.TeamId}:{entrant.DriverName}";

    public static Step8FieldSnapshot BuildFieldSnapshot(
        IEnumerable<SimulationEntrant> entrants,
        SessionType sessionType,
        IReadOnlyDictionary<string, Step8SessionCarryoverSummary>? carryoverByEntrant = null)
    {
        ArgumentNullException.ThrowIfNull(entrants);

        var projectedEntrants = entrants
            .Select(entrant =>
            {
                var key = BuildEntrantKey(entrant);
                return new
                {
                    Key = key,
                    entrant.DriverName,
                    Breakdown = BuildProjectionBreakdown(entrant, sessionType)
                };
            })
            .OrderByDescending(x => x.Breakdown.FinalScore)
            .ThenBy(x => x.DriverName, StringComparer.Ordinal)
            .Select((entry, index) => new Step8ProjectedEntrant(
                entry.Key,
                entry.DriverName,
                index + 1,
                entry.Breakdown.FinalScore,
                entry.Breakdown))
            .ToList();

        var projectedOrder = projectedEntrants.ToDictionary(
            entrant => entrant.EntrantKey,
            entrant => entrant.ProjectedPosition,
            StringComparer.Ordinal);
        var fieldDensity = Math.Clamp((projectedEntrants.Count - 1) / 18d, 0d, 1d);
        var startupContexts = projectedEntrants.ToDictionary(
            entrant => entrant.EntrantKey,
            entrant =>
            {
                var nearbyFieldContext = ResolveNearbyFieldContextInternal(
                    projectedEntrants,
                    entrant.EntrantKey,
                    entrant.ProjectedPosition,
                    fieldDensity);
                Step8SessionCarryoverSummary? carryoverSummary = null;
                if (carryoverByEntrant?.TryGetValue(entrant.EntrantKey, out var resolvedCarryoverSummary) == true)
                {
                    carryoverSummary = resolvedCarryoverSummary;
                }

                return BuildStartupContext(entrant, nearbyFieldContext, carryoverSummary);
            },
            StringComparer.Ordinal);

        return new Step8FieldSnapshot(
            sessionType,
            fieldDensity,
            projectedEntrants,
            projectedOrder,
            startupContexts);
    }

    public static IReadOnlyDictionary<string, int> BuildProjectedOrder(
        IEnumerable<SimulationEntrant> entrants,
        SessionType sessionType) =>
        BuildFieldSnapshot(entrants, sessionType).ProjectedOrder;

    public static double BuildSessionProjectionScore(SimulationEntrant entrant, SessionType sessionType) =>
        BuildProjectionBreakdown(entrant, sessionType).FinalScore;

    public static double NormalizeProjectionScore(double score) =>
        Math.Clamp((score - 34d) / 48d, 0d, 1d);

    public static Step8NearbyFieldContext ResolveNearbyFieldContext(
        Step8FieldSnapshot snapshot,
        string entrantKey,
        int actorPosition)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentException.ThrowIfNullOrWhiteSpace(entrantKey);

        return ResolveNearbyFieldContextInternal(
            snapshot.OrderedEntrants,
            entrantKey,
            actorPosition,
            snapshot.FieldDensity);
    }

    public static Step8SessionCarryoverSummary BuildCarryoverSummary(
        SimulationEntrant finalEntrant,
        SessionMentalSummary sessionSummary)
    {
        var refs = finalEntrant.DriverFoundation.ExternalContextRefs;
        var aggregate = sessionSummary.AggregateInputs;
        var samples = Math.Max(1, aggregate.MinisectorSamples);
        var battleSampleRate = aggregate.BattleSamples / (double)samples;
        var trafficSampleRate = aggregate.TrafficSamples / (double)samples;
        var issueSampleRate = aggregate.IssueSamples / (double)samples;
        var pressure = NormalizeRating(finalEntrant.DriverFoundation.Driver.DynamicState.PressureState.PressureLoad);
        var confidence = NormalizeRating(finalEntrant.DriverFoundation.Driver.DynamicState.ConfidenceState.ConfidenceLevel);
        var form = NormalizeRating(finalEntrant.DriverFoundation.Driver.DynamicState.FormState.FormLevel);
        var recovery = NormalizeRating(finalEntrant.DriverFoundation.Driver.ProfileTruth.ExecutionDescriptors.RecoveryBaseline);
        var adaptation = NormalizeRating(finalEntrant.DriverFoundation.Driver.ProfileTruth.ExecutionDescriptors.AdaptationBaseline);
        var setupBurden = ResolveSetupBurden(refs.SetupBalanceState);
        var setupConfidence = Math.Clamp(
            (ResolveSetupConfidence(refs.SetupBalanceState) * 0.62d) +
            (Math.Max(0d, aggregate.PerformanceTotals.AdaptationSuccessSignal / samples) * 0.22d) +
            (Math.Max(0d, aggregate.PerformanceTotals.ResultVsExpectationSignal / samples) * 0.10d) -
            ((aggregate.PerformanceTotals.ExecutionErrorLoad / samples) * 0.10d) -
            ((aggregate.PerformanceTotals.IssueManagementBurdenSignal / samples) * 0.08d),
            0d,
            1d);
        var lingeringIssueSeverity = refs.VehiclePerformanceState.HasActiveIssue
            ? Math.Clamp(refs.VehiclePerformanceState.IssueSeverity, 0d, 1d)
            : 0d;
        var issueBurden = Math.Clamp(
            (ResolveIssueBurden(refs.VehiclePerformanceState, refs.DrivingIntentContext) * 0.50d) +
            (lingeringIssueSeverity * 0.25d) +
            ((aggregate.PerformanceTotals.IssueManagementBurdenSignal / samples) * 0.45d) +
            (issueSampleRate * 0.20d),
            0d,
            1d);
        var battleIntensity = Math.Clamp(
            (battleSampleRate * 0.55d) +
            ((aggregate.EventCount / (double)samples) * 0.10d) +
            (aggregate.AcuteShockLoad * 0.22d) +
            (Math.Max(0d, aggregate.SignalTotals.PressureIncreaseSignal / samples) * 0.10d),
            0d,
            1d);
        var wetAdaptationSuccess = Math.Clamp(
            (Math.Max(0d, aggregate.PerformanceTotals.AdaptationSuccessSignal / samples) * 0.52d) +
            (adaptation * 0.26d) +
            ((1d - NormalizeWetDiscomfort(finalEntrant.DriverFoundation.Driver.ProfileTruth.Sensitivities.WetDiscomfortSensitivity)) * 0.12d) -
            (issueBurden * 0.08d),
            0d,
            1d);
        var competitiveForm = Math.Clamp(
            (confidence * 0.22d) +
            (form * 0.22d) +
            (Math.Max(0d, aggregate.PerformanceTotals.ResultVsExpectationSignal / samples) * 0.18d) +
            (Math.Max(0d, aggregate.PerformanceTotals.RhythmStabilitySignal / samples) * 0.12d) -
            (pressure * 0.12d) -
            (issueBurden * 0.14d),
            0d,
            1d);
        var recoveryReadiness = Math.Clamp(
            (recovery * 0.28d) +
            ((1d - pressure) * 0.26d) +
            (confidence * 0.10d) +
            (Math.Max(0d, aggregate.SignalTotals.RecoveryOpportunitySignal / samples) * 0.16d) +
            ((1d - issueBurden) * 0.20d),
            0d,
            1d);

        return new Step8SessionCarryoverSummary(
            sessionSummary.SessionName,
            sessionSummary.DrivingMode,
            setupConfidence,
            setupBurden,
            lingeringIssueSeverity,
            issueBurden,
            battleIntensity,
            wetAdaptationSuccess,
            competitiveForm,
            recoveryReadiness,
            new Step8CarryoverDiagnostics(
                confidence,
                pressure,
                form,
                aggregate.PerformanceTotals.AdaptationSuccessSignal / samples,
                aggregate.PerformanceTotals.ResultVsExpectationSignal / samples,
                aggregate.PerformanceTotals.IssueManagementBurdenSignal / samples,
                aggregate.SignalTotals.RecoveryOpportunitySignal / samples,
                battleSampleRate,
                trafficSampleRate,
                issueSampleRate));
    }

    public static double ResolveSetupConfidence(SetupBalanceState setupBalanceState) =>
        Math.Clamp(1d - ResolveSetupBurden(setupBalanceState), 0d, 1d);

    public static double ResolveSetupBurden(SetupBalanceState setupBalanceState)
    {
        var mismatchLoad = Average(
            ResolveMismatchSeverity(setupBalanceState.EntryBalanceMismatch),
            ResolveMismatchSeverity(setupBalanceState.ApexBalanceMismatch),
            ResolveMismatchSeverity(setupBalanceState.ExitBalanceMismatch));
        var extractionPenalty = Math.Max(0d, 1d - Math.Clamp(setupBalanceState.GlobalExtraction, 0.75d, 1.15d)) / 0.25d;
        var consistencyPenalty = Math.Max(0d, 1d - Math.Clamp(setupBalanceState.Consistency, 0.75d, 1.15d)) / 0.25d;

        return Math.Clamp(
            (mismatchLoad * 0.58d) +
            (extractionPenalty * 0.24d) +
            (consistencyPenalty * 0.18d),
            0d,
            1d);
    }

    public static double ResolveIssueBurden(
        VehiclePerformanceState vehiclePerformanceState,
        DriverDrivingIntentContext drivingIntentContext)
    {
        var severity = vehiclePerformanceState.HasActiveIssue
            ? Math.Clamp(vehiclePerformanceState.IssueSeverity, 0d, 1d)
            : 0d;
        var reliabilityExposure = Math.Clamp(1d - vehiclePerformanceState.ReliabilityBuffer, 0d, 1d);
        var deratingExposure = Math.Clamp(1d - vehiclePerformanceState.DeratingResistance, 0d, 1d);
        var conservatism = Math.Clamp(drivingIntentContext.IssueManagementConservatism, 0d, 1d);
        var preservation = Math.Clamp(drivingIntentContext.PreservationIntent, 0d, 1d);

        return Math.Clamp(
            (severity * 0.55d) +
            (reliabilityExposure * 0.20d) +
            (deratingExposure * 0.10d) +
            (conservatism * 0.10d) +
            (preservation * 0.05d),
            0d,
            1d);
    }

    private static Step8ProjectionComponentBreakdown BuildProjectionBreakdown(
        SimulationEntrant entrant,
        SessionType sessionType)
    {
        var driver = entrant.DriverFoundation.Driver;
        var refs = entrant.DriverFoundation.ExternalContextRefs;
        var pace = (
            driver.ProfileTruth.PaceProfile.EntryExecutionBaseline +
            driver.ProfileTruth.PaceProfile.ApexExecutionBaseline +
            driver.ProfileTruth.PaceProfile.ExitExecutionBaseline +
            driver.ProfileTruth.PaceProfile.StraightExecutionBaseline) / 4d;
        var carPace = (
            GetCar(entrant, CarAttribute.PowerOutput) +
            GetCar(entrant, CarAttribute.DragEfficiency) +
            GetCar(entrant, CarAttribute.EntryStability) +
            GetCar(entrant, CarAttribute.MediumSpeedCornering) +
            GetCar(entrant, CarAttribute.HighSpeedCornering)) / 5d;
        var setupConfidence = ResolveSetupConfidence(refs.SetupBalanceState);
        var setupBurden = ResolveSetupBurden(refs.SetupBalanceState);
        var issueBurden = ResolveIssueBurden(refs.VehiclePerformanceState, refs.DrivingIntentContext);
        var confidence = NormalizeRating(driver.DynamicState.ConfidenceState.ConfidenceLevel);
        var form = NormalizeRating(driver.DynamicState.FormState.FormLevel);
        var pressure = NormalizeRating(driver.DynamicState.PressureState.PressureLoad);
        var adaptation = NormalizeRating(driver.ProfileTruth.ExecutionDescriptors.AdaptationBaseline);
        var recovery = NormalizeRating(driver.ProfileTruth.ExecutionDescriptors.RecoveryBaseline);
        var consistency = NormalizeRating(driver.ProfileTruth.ExecutionDescriptors.ConsistencyBaseline);
        var wetness = Math.Clamp(refs.WeatherTrackState.SurfaceWetnessFraction, 0d, 1d);
        var wetReadiness = Math.Clamp(
            0.42d +
            (adaptation * 0.26d) +
            (confidence * 0.12d) +
            (recovery * 0.10d) -
            (issueBurden * 0.16d) -
            (wetness * NormalizeWetDiscomfort(driver.ProfileTruth.Sensitivities.WetDiscomfortSensitivity) * 0.18d),
            0d,
            1d);
        var recoveryReadiness = Math.Clamp(
            (recovery * 0.42d) +
            ((1d - pressure) * 0.28d) +
            (confidence * 0.12d) +
            (wetReadiness * 0.10d) +
            ((1d - issueBurden) * 0.08d),
            0d,
            1d);
        var sessionBiasContribution = sessionType == SessionType.Qualifying
            ? (GetCar(entrant, CarAttribute.SetupWindow) * 0.035d) + (setupConfidence * 5.2d)
            : (GetCar(entrant, CarAttribute.TireManagement) * 0.045d) + (recovery * 3.2d) + (wetReadiness * 2.2d);
        var paceContribution = pace * 0.48d;
        var carPaceContribution = carPace * 0.34d;
        var consistencyContribution = consistency * 6.2d;
        var confidenceContribution = confidence * 4.0d;
        var formContribution = form * 3.0d;
        var pressurePenalty = pressure * 4.0d;
        var issuePenalty = issueBurden * 11.5d;

        return new Step8ProjectionComponentBreakdown(
            paceContribution,
            carPaceContribution,
            consistencyContribution,
            confidenceContribution,
            formContribution,
            sessionBiasContribution,
            pressurePenalty,
            issuePenalty,
            setupConfidence,
            setupBurden,
            wetReadiness,
            issueBurden,
            recoveryReadiness,
            paceContribution +
            carPaceContribution +
            consistencyContribution +
            confidenceContribution +
            formContribution +
            sessionBiasContribution -
            pressurePenalty -
            issuePenalty);
    }

    private static Step8NearbyFieldContext ResolveNearbyFieldContextInternal(
        IReadOnlyList<Step8ProjectedEntrant> orderedEntrants,
        string actorKey,
        int actorPosition,
        double fieldDensity)
    {
        var actor = orderedEntrants.First(entrant => string.Equals(entrant.EntrantKey, actorKey, StringComparison.Ordinal));
        var frontWindow = orderedEntrants
            .Where(entrant => !string.Equals(entrant.EntrantKey, actorKey, StringComparison.Ordinal) &&
                              entrant.ProjectedPosition < actorPosition)
            .OrderByDescending(entrant => entrant.ProjectedPosition)
            .Take(2)
            .Select((entrant, index) => BuildProjectedRival(actor, entrant, index, isFrontWindow: true))
            .ToList();
        var rearWindow = orderedEntrants
            .Where(entrant => !string.Equals(entrant.EntrantKey, actorKey, StringComparison.Ordinal) &&
                              entrant.ProjectedPosition > actorPosition)
            .OrderBy(entrant => entrant.ProjectedPosition)
            .Take(2)
            .Select((entrant, index) => BuildProjectedRival(actor, entrant, index, isFrontWindow: false))
            .ToList();
        var nearbyDeltas = frontWindow
            .Select(rival => Math.Abs(rival.ScoreDelta))
            .Concat(rearWindow.Select(rival => Math.Abs(rival.ScoreDelta)))
            .ToList();
        var packCompression = nearbyDeltas.Count == 0
            ? 0d
            : Math.Clamp(1d - (nearbyDeltas.Average() / 8d), 0d, 1d);
        var opportunityPressure = Math.Clamp(frontWindow.Sum(rival => rival.OpportunityPressure), 0d, 1d);
        var threatPressure = Math.Clamp(rearWindow.Sum(rival => rival.ThreatPressure), 0d, 1d);
        var nearbySampleFactor = (frontWindow.Count + rearWindow.Count) / 4d;
        var trafficCompression = Math.Clamp(
            (fieldDensity * 0.34d) +
            (packCompression * 0.42d) +
            (nearbySampleFactor * 0.16d) +
            (actor.Breakdown.SetupBurden * 0.05d) +
            (actor.Breakdown.IssueBurden * 0.08d),
            0d,
            1d);
        var comparativeBalance = Math.Clamp(
            0.50d +
            ((opportunityPressure - threatPressure) * 0.45d) +
            ((actor.Breakdown.SetupConfidence - actor.Breakdown.SetupBurden) * 0.20d) +
            ((actor.Breakdown.WetReadiness - actor.Breakdown.IssueBurden) * 0.15d),
            0d,
            1d);

        return new Step8NearbyFieldContext(
            frontWindow.FirstOrDefault(),
            rearWindow.FirstOrDefault(),
            frontWindow,
            rearWindow,
            fieldDensity,
            packCompression,
            opportunityPressure,
            threatPressure,
            trafficCompression,
            comparativeBalance);
    }

    private static Step8ProjectedRival BuildProjectedRival(
        Step8ProjectedEntrant actor,
        Step8ProjectedEntrant rival,
        int windowIndex,
        bool isFrontWindow)
    {
        var distanceWeight = windowIndex == 0 ? 1.0d : 0.68d;
        var scoreDelta = rival.ProjectionScore - actor.ProjectionScore;
        var closeness = Math.Clamp(1d - (Math.Abs(scoreDelta) / 10d), 0d, 1d);
        var opportunityPressure = isFrontWindow
            ? Math.Clamp(
                closeness * distanceWeight *
                Math.Clamp(
                    0.48d +
                    (Math.Max(0d, actor.Breakdown.SetupConfidence - actor.Breakdown.SetupBurden) * 0.18d) +
                    (actor.Breakdown.WetReadiness * 0.10d) -
                    (actor.Breakdown.IssueBurden * 0.14d),
                    0.18d,
                    1.10d),
                0d,
                0.75d)
            : 0d;
        var threatPressure = !isFrontWindow
            ? Math.Clamp(
                closeness * distanceWeight *
                Math.Clamp(
                    0.52d +
                    (actor.Breakdown.SetupBurden * 0.14d) +
                    (actor.Breakdown.IssueBurden * 0.18d) +
                    ((1d - actor.Breakdown.RecoveryReadiness) * 0.12d),
                    0.18d,
                    1.15d),
                0d,
                0.75d)
            : 0d;

        return new Step8ProjectedRival(
            rival.EntrantKey,
            rival.DriverName,
            rival.ProjectedPosition,
            rival.ProjectionScore,
            scoreDelta,
            threatPressure,
            opportunityPressure);
    }

    private static Step8SessionStartupContext BuildStartupContext(
        Step8ProjectedEntrant actor,
        Step8NearbyFieldContext nearbyFieldContext,
        Step8SessionCarryoverSummary? carryoverSummary)
    {
        var primaryAttack = nearbyFieldContext.PrimaryAttackRival;
        var primaryDefense = nearbyFieldContext.PrimaryDefenseRival;
        var carryoverBattle = carryoverSummary?.BattleIntensity ?? 0d;
        var carryoverIssue = carryoverSummary?.IssueBurden ?? 0d;
        var gapToAttackWindowSeconds = primaryAttack is null
            ? 2.40d
            : Math.Clamp(
                0.28d +
                (Math.Max(0d, primaryAttack.ScoreDelta) * 0.22d) +
                (actor.Breakdown.IssueBurden * 0.20d) +
                (actor.Breakdown.SetupBurden * 0.12d) -
                (nearbyFieldContext.OpportunityPressure * 0.18d),
                0.14d,
                2.40d);
        var gapToDefenseWindowSeconds = primaryDefense is null
            ? 2.40d
            : Math.Clamp(
                0.30d +
                (Math.Max(0d, -primaryDefense.ScoreDelta) * 0.18d) +
                (actor.Breakdown.SetupConfidence * 0.06d) -
                (nearbyFieldContext.ThreatPressure * 0.18d),
                0.14d,
                2.40d);
        var startupBattleSeed = Math.Clamp(
            (nearbyFieldContext.PackCompression * 0.26d) +
            (Math.Max(nearbyFieldContext.OpportunityPressure, nearbyFieldContext.ThreatPressure) * 0.24d) +
            (carryoverBattle * 0.24d) +
            (nearbyFieldContext.TrafficCompression * 0.08d) -
            (actor.Breakdown.IssueBurden * 0.10d),
            0d,
            1d);
        var startupTrafficSeed = Math.Clamp(
            (nearbyFieldContext.TrafficCompression * 0.52d) +
            (nearbyFieldContext.FieldDensity * 0.18d) +
            (carryoverBattle * 0.06d) +
            (carryoverIssue * 0.04d),
            0d,
            1d);
        var startupIssueSeed = Math.Clamp(
            Math.Max(actor.Breakdown.IssueBurden * 0.55d, carryoverIssue * 0.72d) +
            ((carryoverSummary?.LingeringIssueSeverity ?? 0d) * 0.18d),
            0d,
            1d);
        var nearbyEntrantKeys = nearbyFieldContext.FrontWindow
            .Select(rival => rival.EntrantKey)
            .Concat(nearbyFieldContext.RearWindow.Select(rival => rival.EntrantKey))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        return new Step8SessionStartupContext(
            actor.EntrantKey,
            actor.ProjectedPosition,
            primaryAttack?.EntrantKey,
            primaryDefense?.EntrantKey,
            nearbyEntrantKeys,
            gapToAttackWindowSeconds,
            gapToDefenseWindowSeconds,
            startupBattleSeed,
            startupTrafficSeed,
            startupIssueSeed,
            nearbyFieldContext.OpportunityPressure,
            nearbyFieldContext.ThreatPressure,
            nearbyFieldContext.PackCompression,
            actor.Breakdown,
            nearbyFieldContext,
            carryoverSummary);
    }

    private static int GetCar(SimulationEntrant entrant, CarAttribute attribute) =>
        entrant.CarSnapshot.Attributes.TryGetValue(attribute, out var value) ? value : 50;

    private static double NormalizeRating(double value) =>
        Math.Clamp((Math.Clamp(value, 1d, 99d) - 1d) / 98d, 0d, 1d);

    private static double NormalizeWetDiscomfort(double value) =>
        Math.Clamp((Math.Clamp(value, 0d, 1d) - 0.20d) / 0.80d, 0d, 1d);

    private static double ResolveMismatchSeverity(double mismatch) =>
        Math.Clamp(Math.Abs(mismatch) / 0.85d, 0d, 1d);

    private static double Average(params double[] values) =>
        values.Length == 0 ? 0d : values.Average();
}
