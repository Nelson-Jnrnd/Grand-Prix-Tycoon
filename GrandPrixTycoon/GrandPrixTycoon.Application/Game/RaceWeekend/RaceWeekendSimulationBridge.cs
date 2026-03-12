using GrandPrixTycoon.Domain.Management.Car;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

public sealed class RaceWeekendSimulationBridge : IRaceWeekendSimulationBridge
{
    public SimulationBridgeResult Build(RaceWeekendSimulationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var entrants = context.Entrants
            .Select(entrant => BuildEntrantProfile(context.TrackProfile, entrant))
            .ToList();

        return new SimulationBridgeResult(context.TrackProfile, entrants);
    }

    private static EntrantSimulationProfile BuildEntrantProfile(
        TrackDemandProfile trackProfile,
        SimulationEntrant entrant)
    {
        var setupExtraction = Scale(entrant.CarSnapshot, CarAttribute.SetupWindow, 0.90, 1.08);
        var tireRetention = Scale(entrant.CarSnapshot, CarAttribute.TireManagement, 0.94, 1.07)
            * Scale(entrant.DriverProfile.TirePreservation, 0.96, 1.05);
        var reliabilityScore = Scale(
            (entrant.CarSnapshot.ReliabilityRating + GetCar(entrant.CarSnapshot, CarAttribute.Reliability)) / 2.0,
            0.70,
            1.10);
        var consistency = Scale(entrant.DriverProfile.Consistency, 0.92, 1.08)
            * Scale(entrant.CarSnapshot, CarAttribute.SetupWindow, 0.97, 1.03);

        var performance = new MinisectorPerformanceProfile(
            EntryLow: BuildEntry(entrant, MinisectorSpeedClass.Low, setupExtraction),
            EntryMedium: BuildEntry(entrant, MinisectorSpeedClass.Medium, setupExtraction),
            EntryHigh: BuildEntry(entrant, MinisectorSpeedClass.High, setupExtraction),
            ApexLow: BuildApex(entrant, MinisectorSpeedClass.Low, setupExtraction),
            ApexMedium: BuildApex(entrant, MinisectorSpeedClass.Medium, setupExtraction),
            ApexHigh: BuildApex(entrant, MinisectorSpeedClass.High, setupExtraction),
            ExitLow: BuildExit(entrant, MinisectorSpeedClass.Low, setupExtraction),
            ExitMedium: BuildExit(entrant, MinisectorSpeedClass.Medium, setupExtraction),
            ExitHigh: BuildExit(entrant, MinisectorSpeedClass.High, setupExtraction),
            StraightLow: BuildStraight(entrant, setupExtraction, 0.96),
            StraightMedium: BuildStraight(entrant, setupExtraction, 1.00),
            StraightHigh: BuildStraight(entrant, setupExtraction, 1.03));

        var qualifyingBase = trackProfile.Minisectors.Sum(m => ResolvePerformance(performance, m) * m.Weight);
        var raceBase = qualifyingBase * tireRetention * consistency;
        var retirementRisk = Math.Clamp(0.02 + ((1.0 - reliabilityScore) * 0.16), 0.01, 0.18);

        return new EntrantSimulationProfile(
            entrant,
            performance,
            setupExtraction,
            consistency,
            tireRetention,
            reliabilityScore,
            qualifyingBase,
            raceBase,
            retirementRisk);
    }

    private static double BuildEntry(SimulationEntrant entrant, MinisectorSpeedClass speed, double extraction)
    {
        var baseScore = speed switch
        {
            MinisectorSpeedClass.Low =>
                (GetCar(entrant.CarSnapshot, CarAttribute.EntryStability) * 0.40) +
                (GetCar(entrant.CarSnapshot, CarAttribute.TurnInResponse) * 0.30) +
                (GetCar(entrant.CarSnapshot, CarAttribute.LowSpeedCornering) * 0.20) +
                (GetCar(entrant.CarSnapshot, CarAttribute.Traction) * 0.10),
            MinisectorSpeedClass.Medium =>
                (GetCar(entrant.CarSnapshot, CarAttribute.EntryStability) * 0.35) +
                (GetCar(entrant.CarSnapshot, CarAttribute.TurnInResponse) * 0.30) +
                (GetCar(entrant.CarSnapshot, CarAttribute.MediumSpeedCornering) * 0.25) +
                (GetCar(entrant.CarSnapshot, CarAttribute.HighSpeedStability) * 0.10),
            _ =>
                (GetCar(entrant.CarSnapshot, CarAttribute.EntryStability) * 0.35) +
                (GetCar(entrant.CarSnapshot, CarAttribute.HighSpeedStability) * 0.30) +
                (GetCar(entrant.CarSnapshot, CarAttribute.TurnInResponse) * 0.15) +
                (GetCar(entrant.CarSnapshot, CarAttribute.HighSpeedCornering) * 0.20)
        };

        var driverModifier = DriverBlend(
            entrant.DriverProfile.BrakingCommitment,
            entrant.DriverProfile.CornerPrecision);

        return baseScore * extraction * driverModifier;
    }

    private static double BuildApex(SimulationEntrant entrant, MinisectorSpeedClass speed, double extraction)
    {
        var baseScore = speed switch
        {
            MinisectorSpeedClass.Low =>
                (GetCar(entrant.CarSnapshot, CarAttribute.LowSpeedCornering) * 0.70) +
                (GetCar(entrant.CarSnapshot, CarAttribute.TurnInResponse) * 0.15) +
                (GetCar(entrant.CarSnapshot, CarAttribute.EntryStability) * 0.15),
            MinisectorSpeedClass.Medium =>
                (GetCar(entrant.CarSnapshot, CarAttribute.MediumSpeedCornering) * 0.70) +
                (GetCar(entrant.CarSnapshot, CarAttribute.TurnInResponse) * 0.10) +
                (GetCar(entrant.CarSnapshot, CarAttribute.EntryStability) * 0.10) +
                (GetCar(entrant.CarSnapshot, CarAttribute.HighSpeedStability) * 0.10),
            _ =>
                (GetCar(entrant.CarSnapshot, CarAttribute.HighSpeedCornering) * 0.55) +
                (GetCar(entrant.CarSnapshot, CarAttribute.HighSpeedStability) * 0.30) +
                (GetCar(entrant.CarSnapshot, CarAttribute.EntryStability) * 0.15)
        };

        return baseScore * extraction * Scale(entrant.DriverProfile.CornerPrecision, 0.96, 1.05);
    }

    private static double BuildExit(SimulationEntrant entrant, MinisectorSpeedClass speed, double extraction)
    {
        var energy = GetCar(entrant.CarSnapshot, CarAttribute.EnergyDeployment);
        var baseScore = speed switch
        {
            MinisectorSpeedClass.Low =>
                (GetCar(entrant.CarSnapshot, CarAttribute.Traction) * 0.45) +
                (GetCar(entrant.CarSnapshot, CarAttribute.LowSpeedCornering) * 0.20) +
                (GetCar(entrant.CarSnapshot, CarAttribute.PowerOutput) * 0.20) +
                (GetCar(entrant.CarSnapshot, CarAttribute.TurnInResponse) * 0.05) +
                (energy * 0.10),
            MinisectorSpeedClass.Medium =>
                (GetCar(entrant.CarSnapshot, CarAttribute.Traction) * 0.35) +
                (GetCar(entrant.CarSnapshot, CarAttribute.MediumSpeedCornering) * 0.25) +
                (GetCar(entrant.CarSnapshot, CarAttribute.PowerOutput) * 0.25) +
                (GetCar(entrant.CarSnapshot, CarAttribute.DragEfficiency) * 0.15),
            _ =>
                (GetCar(entrant.CarSnapshot, CarAttribute.HighSpeedCornering) * 0.25) +
                (GetCar(entrant.CarSnapshot, CarAttribute.HighSpeedStability) * 0.20) +
                (GetCar(entrant.CarSnapshot, CarAttribute.PowerOutput) * 0.30) +
                (GetCar(entrant.CarSnapshot, CarAttribute.DragEfficiency) * 0.25)
        };

        return baseScore * extraction * Scale(entrant.DriverProfile.TractionApplication, 0.96, 1.05);
    }

    private static double BuildStraight(SimulationEntrant entrant, double extraction, double speedFactor)
    {
        var energy = GetCar(entrant.CarSnapshot, CarAttribute.EnergyDeployment);
        var baseScore =
            (GetCar(entrant.CarSnapshot, CarAttribute.PowerOutput) * 0.50) +
            (GetCar(entrant.CarSnapshot, CarAttribute.DragEfficiency) * 0.35) +
            (energy * 0.15);

        return baseScore * extraction * speedFactor;
    }

    private static double ResolvePerformance(
        MinisectorPerformanceProfile profile,
        MinisectorDefinition minisector) =>
        (minisector.Phase, minisector.SpeedClass) switch
        {
            (MinisectorPhase.Entry, MinisectorSpeedClass.Low) => profile.EntryLow,
            (MinisectorPhase.Entry, MinisectorSpeedClass.Medium) => profile.EntryMedium,
            (MinisectorPhase.Entry, MinisectorSpeedClass.High) => profile.EntryHigh,
            (MinisectorPhase.Apex, MinisectorSpeedClass.Low) => profile.ApexLow,
            (MinisectorPhase.Apex, MinisectorSpeedClass.Medium) => profile.ApexMedium,
            (MinisectorPhase.Apex, MinisectorSpeedClass.High) => profile.ApexHigh,
            (MinisectorPhase.Exit, MinisectorSpeedClass.Low) => profile.ExitLow,
            (MinisectorPhase.Exit, MinisectorSpeedClass.Medium) => profile.ExitMedium,
            (MinisectorPhase.Exit, MinisectorSpeedClass.High) => profile.ExitHigh,
            (MinisectorPhase.Straight, MinisectorSpeedClass.Low) => profile.StraightLow,
            (MinisectorPhase.Straight, MinisectorSpeedClass.Medium) => profile.StraightMedium,
            _ => profile.StraightHigh
        };

    private static double GetCar(CarSnapshot snapshot, CarAttribute attribute) =>
        snapshot.Attributes.TryGetValue(attribute, out var value) ? value : 50;

    private static double Scale(CarSnapshot snapshot, CarAttribute attribute, double min, double max) =>
        Scale(GetCar(snapshot, attribute), min, max);

    private static double Scale(double value, double min, double max) =>
        min + ((Math.Clamp(value, 1, 99) - 1) / 98.0 * (max - min));

    private static double DriverBlend(double primary, double secondary) =>
        (Scale(primary, 0.96, 1.05) + Scale(secondary, 0.96, 1.05)) / 2.0;
}
