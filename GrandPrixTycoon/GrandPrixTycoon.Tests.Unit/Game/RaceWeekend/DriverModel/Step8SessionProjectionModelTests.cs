using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Tests.Unit.Game.RaceWeekend.DriverModel;

public sealed class Step8SessionProjectionModelTests
{
    [Fact]
    public void BuildCarryoverSummary_ReflectsSetupIssueBattleAndFormSignals()
    {
        var entrant = DriverSimulationTestData.CreateEntrant();
        entrant = entrant.WithDriverFoundation(
            entrant.DriverFoundation with
            {
                Driver = entrant.DriverFoundation.Driver with
                {
                    DynamicState = entrant.DriverFoundation.Driver.DynamicState with
                    {
                        ConfidenceState = entrant.DriverFoundation.Driver.DynamicState.ConfidenceState with
                        {
                            ConfidenceLevel = 44d,
                            RecentConfidenceShock = 0.22d
                        },
                        PressureState = entrant.DriverFoundation.Driver.DynamicState.PressureState with
                        {
                            PressureLoad = 63d,
                            PressureSpike = 0.18d
                        },
                        FormState = entrant.DriverFoundation.Driver.DynamicState.FormState with
                        {
                            FormLevel = 47d
                        }
                    }
                },
                ExternalContextRefs = entrant.DriverFoundation.ExternalContextRefs with
                {
                    SetupBalanceState = entrant.DriverFoundation.ExternalContextRefs.SetupBalanceState with
                    {
                        GlobalExtraction = 0.93d,
                        Consistency = 0.95d,
                        EntryBalanceMismatch = 0.58d,
                        ApexBalanceMismatch = 0.44d,
                        ExitBalanceMismatch = 0.70d
                    },
                    VehiclePerformanceState = entrant.DriverFoundation.ExternalContextRefs.VehiclePerformanceState with
                    {
                        HasActiveIssue = true,
                        IssueSeverity = 0.66d,
                        ReliabilityBuffer = 0.83d,
                        DeratingResistance = 0.80d,
                        FailureResistance = 0.79d
                    },
                    WeatherTrackState = entrant.DriverFoundation.ExternalContextRefs.WeatherTrackState with
                    {
                        SurfaceWetnessFraction = 0.68d,
                        VisibilityFraction = 0.74d,
                        SurfaceStateClass = SurfaceStateClass.Wet
                    }
                }
            });
        var sessionSummary = new SessionMentalSummary(
            "Qualifying",
            SessionDrivingMode.Qualifying,
            LapCount: 1,
            AggregateInputs: new MentalAggregateInputs(
                new MentalTransitionSignalSet(1.2d, 0.6d, 0.4d, 0.2d, 0.8d, 0.2d, 0.9d, 0.1d, 0.3d),
                new MentalPerformanceSummary(0.8d, 0.5d, 0.2d, 1.1d, 0.7d, -0.2d, 0.7d),
                AcuteShockLoad: 0.24d,
                RoutineTrendLoad: 1.6d,
                MinisectorSamples: 3,
                EventCount: 2,
                BattleSamples: 2,
                TrafficSamples: 1,
                IssueSamples: 2));

        var carryover = Step8SessionProjectionModel.BuildCarryoverSummary(entrant, sessionSummary);

        Assert.True(carryover.SetupConfidence < 0.5d);
        Assert.True(carryover.SetupBurden > 0.3d);
        Assert.True(carryover.IssueBurden > 0.4d);
        Assert.True(carryover.BattleIntensity > 0.2d);
        Assert.True(carryover.WetAdaptationSuccess > 0d);
        Assert.True(carryover.RecoveryReadiness > 0d);
        Assert.True(carryover.Diagnostics.AggregateIssueSignal > 0d);
        Assert.True(carryover.Diagnostics.BattleSampleRate > 0d);
    }

    [Fact]
    public void BuildProjectedOrder_RanksCalmWellPreparedEntrantAheadOfBurdenedRival()
    {
        var strongEntrant = DriverSimulationTestData.CreateEntrant(driverPageId: 91, driverName: "Prepared Driver");
        strongEntrant = strongEntrant.WithDriverFoundation(
            strongEntrant.DriverFoundation with
            {
                Driver = strongEntrant.DriverFoundation.Driver with
                {
                    DynamicState = strongEntrant.DriverFoundation.Driver.DynamicState with
                    {
                        ConfidenceState = strongEntrant.DriverFoundation.Driver.DynamicState.ConfidenceState with
                        {
                            ConfidenceLevel = 66d
                        },
                        FormState = strongEntrant.DriverFoundation.Driver.DynamicState.FormState with
                        {
                            FormLevel = 61d
                        }
                    }
                },
                ExternalContextRefs = strongEntrant.DriverFoundation.ExternalContextRefs with
                {
                    SetupBalanceState = strongEntrant.DriverFoundation.ExternalContextRefs.SetupBalanceState with
                    {
                        GlobalExtraction = 1.04d,
                        Consistency = 1.03d,
                        EntryBalanceMismatch = 0.08d,
                        ApexBalanceMismatch = 0.06d,
                        ExitBalanceMismatch = 0.10d
                    }
                }
            });
        var burdenedEntrant = DriverSimulationTestData.CreateEntrant(driverPageId: 92, driverName: "Burdened Driver");
        burdenedEntrant = burdenedEntrant.WithDriverFoundation(
            burdenedEntrant.DriverFoundation with
            {
                Driver = burdenedEntrant.DriverFoundation.Driver with
                {
                    DynamicState = burdenedEntrant.DriverFoundation.Driver.DynamicState with
                    {
                        ConfidenceState = burdenedEntrant.DriverFoundation.Driver.DynamicState.ConfidenceState with
                        {
                            ConfidenceLevel = 42d
                        },
                        PressureState = burdenedEntrant.DriverFoundation.Driver.DynamicState.PressureState with
                        {
                            PressureLoad = 62d
                        },
                        FormState = burdenedEntrant.DriverFoundation.Driver.DynamicState.FormState with
                        {
                            FormLevel = 45d
                        }
                    }
                },
                ExternalContextRefs = burdenedEntrant.DriverFoundation.ExternalContextRefs with
                {
                    SetupBalanceState = burdenedEntrant.DriverFoundation.ExternalContextRefs.SetupBalanceState with
                    {
                        GlobalExtraction = 0.94d,
                        Consistency = 0.95d,
                        EntryBalanceMismatch = 0.56d,
                        ApexBalanceMismatch = 0.42d,
                        ExitBalanceMismatch = 0.72d
                    },
                    VehiclePerformanceState = burdenedEntrant.DriverFoundation.ExternalContextRefs.VehiclePerformanceState with
                    {
                        HasActiveIssue = true,
                        IssueSeverity = 0.62d,
                        ReliabilityBuffer = 0.82d,
                        DeratingResistance = 0.80d,
                        FailureResistance = 0.79d
                    },
                    DrivingIntentContext = burdenedEntrant.DriverFoundation.ExternalContextRefs.DrivingIntentContext with
                    {
                        PreservationIntent = 0.68d,
                        IssueManagementConservatism = 0.72d
                    }
                }
            });

        var projectedOrder = Step8SessionProjectionModel.BuildProjectedOrder(
            [burdenedEntrant, strongEntrant],
            SessionType.FeatureRace);

        Assert.Equal(1, projectedOrder[Step8SessionProjectionModel.BuildEntrantKey(strongEntrant)]);
        Assert.Equal(2, projectedOrder[Step8SessionProjectionModel.BuildEntrantKey(burdenedEntrant)]);
        Assert.True(
            Step8SessionProjectionModel.BuildSessionProjectionScore(strongEntrant, SessionType.FeatureRace) >
            Step8SessionProjectionModel.BuildSessionProjectionScore(burdenedEntrant, SessionType.FeatureRace));
    }

    [Fact]
    public void BuildFieldSnapshot_BuildsBroaderNearbyFieldContextAndStartupDiagnostics()
    {
        var entrants = new[]
        {
            DriverSimulationTestData.CreateEntrant(driverPageId: 101, driverName: "Front Runner"),
            DriverSimulationTestData.CreateEntrant(driverPageId: 102, driverName: "Attack Window"),
            DriverSimulationTestData.CreateEntrant(driverPageId: 103, driverName: "Subject"),
            DriverSimulationTestData.CreateEntrant(driverPageId: 104, driverName: "Rear Threat"),
            DriverSimulationTestData.CreateEntrant(driverPageId: 105, driverName: "Traffic Tail")
        };

        var snapshot = Step8SessionProjectionModel.BuildFieldSnapshot(entrants, SessionType.FeatureRace);
        var subjectKey = Step8SessionProjectionModel.BuildEntrantKey(entrants[2]);
        var startup = snapshot.StartupContexts[subjectKey];

        Assert.True(snapshot.OrderedEntrants.Count >= 5);
        Assert.True(startup.NearbyFieldContext.FrontWindow.Count >= 1);
        Assert.True(startup.NearbyFieldContext.RearWindow.Count >= 1);
        Assert.True(startup.NearbyEntrantKeys.Count >= 2);
        Assert.True(startup.StartupPackCompression >= 0d);
        Assert.True(startup.StartupOpportunityPressure >= 0d);
        Assert.True(startup.StartupThreatPressure >= 0d);
        Assert.NotNull(startup.PrimaryAttackTargetKey);
        Assert.NotNull(startup.PrimaryDefenseTargetKey);
    }
}
