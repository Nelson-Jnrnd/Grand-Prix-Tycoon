using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.Management.Car;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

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
    double RecoveryReadiness);

internal static class Step8SessionProjectionModel
{
    public static string BuildEntrantKey(SimulationEntrant entrant) =>
        entrant.DriverPageId?.ToString() ?? $"{entrant.TeamId}:{entrant.DriverName}";

    public static IReadOnlyDictionary<string, int> BuildProjectedOrder(
        IEnumerable<SimulationEntrant> entrants,
        SessionType sessionType) =>
        entrants
            .OrderByDescending(x => BuildSessionProjectionScore(x, sessionType))
            .ThenBy(x => x.DriverName, StringComparer.Ordinal)
            .Select((entrant, index) => new { Key = BuildEntrantKey(entrant), Position = index + 1 })
            .ToDictionary(x => x.Key, x => x.Position, StringComparer.Ordinal);

    public static double BuildSessionProjectionScore(SimulationEntrant entrant, SessionType sessionType)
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
        var sessionBias = sessionType == SessionType.Qualifying
            ? (GetCar(entrant, CarAttribute.SetupWindow) * 0.035d) + (setupConfidence * 5.2d)
            : (GetCar(entrant, CarAttribute.TireManagement) * 0.045d) + (recovery * 3.2d) + (wetReadiness * 2.2d);

        return (pace * 0.48d) +
               (carPace * 0.34d) +
               (consistency * 6.2d) +
               (confidence * 4.0d) +
               (form * 3.0d) +
               sessionBias -
               (pressure * 4.0d) -
               (issueBurden * 11.5d);
    }

    public static double NormalizeProjectionScore(double score) =>
        Math.Clamp((score - 34d) / 48d, 0d, 1d);

    public static Step8SessionCarryoverSummary BuildCarryoverSummary(
        SimulationEntrant finalEntrant,
        SessionMentalSummary sessionSummary)
    {
        var refs = finalEntrant.DriverFoundation.ExternalContextRefs;
        var aggregate = sessionSummary.AggregateInputs;
        var samples = Math.Max(1, aggregate.MinisectorSamples);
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
            ((aggregate.IssueSamples / (double)samples) * 0.20d),
            0d,
            1d);
        var battleIntensity = Math.Clamp(
            ((aggregate.BattleSamples / (double)samples) * 0.55d) +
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
            recoveryReadiness);
    }

    public static double ResolveSetupConfidence(SetupBalanceState setupBalanceState) =>
        Math.Clamp(
            1d - ResolveSetupBurden(setupBalanceState),
            0d,
            1d);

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
