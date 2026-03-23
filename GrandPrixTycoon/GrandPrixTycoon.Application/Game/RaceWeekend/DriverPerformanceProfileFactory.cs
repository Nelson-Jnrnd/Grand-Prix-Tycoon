using GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;
using GrandPrixTycoon.Domain.Management.Car;
using GrandPrixTycoon.Domain.Racing;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

public sealed class DriverPerformanceProfileFactory : IDriverPerformanceProfileFactory
{
    public DriverSimulationFoundation Create(
        Guid gameId,
        RaceWeekendContext weekend,
        string seriesSlug,
        EntryDriverInfo driver,
        int? teamId,
        string teamName,
        CarSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(driver);
        ArgumentNullException.ThrowIfNull(weekend);
        ArgumentNullException.ThrowIfNull(snapshot);

        // Deterministic placeholder until later driver-model batches replace seeded scaffolding.
        var key = $"{gameId:N}:{weekend.RaceId}:{seriesSlug}:{teamId}:{driver.PageId}:{driver.DriverName}";
        var paceProfile = new DriverPaceProfile(
            EntryExecutionBaseline: StableRandom.Range(42, 84, key, "entry"),
            ApexExecutionBaseline: StableRandom.Range(42, 84, key, "apex"),
            ExitExecutionBaseline: StableRandom.Range(42, 84, key, "exit"),
            StraightExecutionBaseline: StableRandom.Range(42, 84, key, "straight"));

        var profileTruth = new DriverProfileTruth(
            paceProfile,
            new DriverExecutionDescriptorProfile(
                ConsistencyBaseline: StableRandom.Range(40, 86, key, "consistency"),
                AdaptationBaseline: StableRandom.Range(40, 82, key, "adaptation"),
                RecoveryBaseline: StableRandom.Range(38, 80, key, "recovery")),
            new DriverMentalDescriptorProfile(
                ComposureBaseline: StableRandom.Range(40, 84, key, "composure"),
                DisciplineBaseline: StableRandom.Range(38, 82, key, "discipline"),
                CooperationBaseline: StableRandom.Range(42, 80, key, "cooperation"),
                PressureToleranceBaseline: StableRandom.Range(40, 84, key, "pressure")),
            new DriverSensitivityProfile(
                EntryBalanceSensitivity: StableRandom.Range(0.25, 0.75, key, "entry-balance"),
                ApexBalanceSensitivity: StableRandom.Range(0.25, 0.75, key, "apex-balance"),
                ExitBalanceSensitivity: StableRandom.Range(0.25, 0.75, key, "exit-balance"),
                UndersteerComfortBias: StableRandom.Range(0.25, 0.75, key, "understeer"),
                OversteerComfortBias: StableRandom.Range(0.25, 0.75, key, "oversteer"),
                TirePreservationTendency: StableRandom.Range(0.25, 0.75, key, "tire-preservation"),
                WetDiscomfortSensitivity: StableRandom.Range(0.25, 0.75, key, "wet-discomfort")));

        var dynamicState = new DriverDynamicState(
            new ConfidenceState(55d, 0d, 50d, 0d),
            new MoraleState(55d, 0d, 55d, 55d),
            new PressureState(45d, 0d, 0d),
            new FormState(50d, 0d),
            new AvailabilityState(10d, 10d));

        var familiarityState = new DriverFamiliarityState(
            new CarFamiliarityState(60d, 60d, 55d),
            new TeamFamiliarityState(60d, 58d, 58d),
            new TrackFamiliarityState(weekend.TrackId, 55d, 55d));

        var relationships = new Dictionary<RelationshipTargetKey, DirectionalRelationshipRecord>
        {
            [new RelationshipTargetKey($"{teamId ?? 0}:race-engineer", RelationshipTargetRole.RaceEngineer, "weekend")] =
                new(Trust: 55d, Respect: 55d, CommunicationQuality: 55d, ObedienceAlignment: 55d, Resentment: 0d, SupportFeeling: 55d, Stability: 55d)
        };

        var modelRoot = new DriverModelRoot(
            new DriverIdentity(driver.PageId, driver.DriverName, teamId, teamName),
            profileTruth,
            dynamicState,
            familiarityState,
            new DriverRelationshipState(relationships));

        var beliefState = DriverSimulationPlaceholderDefaults.BuildBeliefStateFromTruth(profileTruth);
        var reliabilityScalar = ScaleReliability(snapshot);
        var compound = DriverSimulationPlaceholderDefaults.BuildNeutralTireCompound();

        return new DriverSimulationFoundation(
            modelRoot,
            beliefState,
            DriverSimulationPlaceholderDefaults.BuildNeutralTireState(compoundId: compound.CompoundId),
            new DriverExternalContextRefs(
                TireCompoundDefinition: compound,
                VehiclePerformanceState: DriverSimulationPlaceholderDefaults.BuildNeutralVehiclePerformanceState(
                    reliabilityScalar,
                    reliabilityScalar,
                    reliabilityScalar),
                SetupBalanceState: DriverSimulationPlaceholderDefaults.BuildNeutralSetupBalanceState(),
                WeatherTrackState: DriverSimulationPlaceholderDefaults.BuildNeutralWeatherTrackState(),
                SessionContext: DriverSimulationPlaceholderDefaults.BuildNeutralSessionContext(
                    $"{seriesSlug} Weekend",
                    weekend.TrackId,
                    weekend.TrackName),
                DrivingIntentContext: DriverSimulationPlaceholderDefaults.BuildNeutralDrivingIntent()));
    }

    private static double ScaleReliability(CarSnapshot snapshot)
    {
        var reliabilityRating = (snapshot.ReliabilityRating + ResolveAttribute(snapshot, CarAttribute.Reliability)) / 2d;
        return 0.90 + (((Math.Clamp(reliabilityRating, 1d, 99d) - 1d) / 98d) * 0.15);
    }

    private static double ResolveAttribute(CarSnapshot snapshot, CarAttribute attribute) =>
        snapshot.Attributes.TryGetValue(attribute, out var value)
            ? value
            : 50d;
}
