using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Tests.Unit.Game.RaceWeekend.DriverModel;

public sealed class DriverSimulationPipelineIntegrationTests
{
    [Fact]
    public void ExecuteMinisector_FlowsSharedOutputsIntoTireInputs()
    {
        var pipeline = new DriverSimulationPipeline();
        var result = pipeline.ExecuteMinisector(DriverSimulationTestData.CreateRequest());

        Assert.Equal(result.FinalDerivedOutputs.TireInteraction.EntrySlipDemand, result.TireModelInput.DriverInteractionInput.EntrySlipDemand);
        Assert.Equal(result.FinalDerivedOutputs.TireInteraction.ApexScrubDemand, result.TireModelInput.DriverInteractionInput.ApexScrubDemand);
        Assert.Equal(result.FinalDerivedOutputs.TireInteraction.ExitTractionSlipDemand, result.TireModelInput.DriverInteractionInput.ExitTractionSlipDemand);
        Assert.Equal(result.FinalDerivedOutputs.TireInteraction.ConditionAdaptationQuality, result.TireModelInput.DriverInteractionInput.ConditionAdaptationQuality);
    }

    [Fact]
    public void Build_BridgeAggregationRespondsToRealTireState()
    {
        var bridge = new RaceWeekendSimulationBridge(new DriverSimulationPipeline());
        var freshEntrant = DriverSimulationTestData.CreateEntrant();
        var degradedEntrant = freshEntrant with
        {
            DriverFoundation = freshEntrant.DriverFoundation.WithTireState(
                freshEntrant.DriverFoundation.TireState with
                {
                    FrontAxle = freshEntrant.DriverFoundation.TireState.FrontAxle with
                    {
                        WearFraction = 0.42d,
                        SurfaceTemperatureC = 122d,
                        CarcassTemperatureC = 104d,
                        ConditionLossFraction = 0.28d
                    },
                    RearAxle = freshEntrant.DriverFoundation.TireState.RearAxle with
                    {
                        WearFraction = 0.39d,
                        SurfaceTemperatureC = 118d,
                        CarcassTemperatureC = 101d,
                        ConditionLossFraction = 0.24d
                    }
                })
        };

        var freshProfile = Assert.Single(bridge.Build(DriverSimulationTestData.CreateContext(freshEntrant)).Entrants);
        var degradedProfile = Assert.Single(bridge.Build(DriverSimulationTestData.CreateContext(degradedEntrant)).Entrants);

        Assert.True(degradedProfile.EffectivePerformance.EntryMedium < freshProfile.EffectivePerformance.EntryMedium);
        Assert.True(degradedProfile.SessionPace.RacePace < freshProfile.SessionPace.RacePace);
        Assert.True(degradedProfile.Modifiers.RacePaceRetention < freshProfile.Modifiers.RacePaceRetention);
    }

    [Fact]
    public void Build_BridgeAggregationRespondsToWetSetupAndIssueContext()
    {
        var bridge = new RaceWeekendSimulationBridge(new DriverSimulationPipeline());
        var baselineEntrant = DriverSimulationTestData.CreateEntrant();
        var stressedEntrant = baselineEntrant.WithDriverFoundation(
            baselineEntrant.DriverFoundation with
            {
                ExternalContextRefs = baselineEntrant.DriverFoundation.ExternalContextRefs with
                {
                    WeatherTrackState = baselineEntrant.DriverFoundation.ExternalContextRefs.WeatherTrackState with
                    {
                        SurfaceWetnessFraction = 0.74d,
                        StandingWaterFraction = 0.20d,
                        VisibilityFraction = 0.72d,
                        SurfaceStateClass = SurfaceStateClass.Wet
                    },
                    SetupBalanceState = DriverSimulationPlaceholderDefaults.BuildNeutralSetupBalanceState(
                        new Dictionary<MinisectorKey, double>
                        {
                            [new(MinisectorPhase.Entry, MinisectorSpeedClass.Medium)] = -2.4d,
                            [new(MinisectorPhase.Exit, MinisectorSpeedClass.Medium)] = -2.1d
                        }) with
                        {
                            GlobalExtraction = 0.95d,
                            Consistency = 0.96d,
                            EntryBalanceMismatch = 0.62d,
                            ApexBalanceMismatch = 0.48d,
                            ExitBalanceMismatch = 0.68d
                        },
                    VehiclePerformanceState = new VehiclePerformanceState(
                        ReliabilityBuffer: 0.86d,
                        DeratingResistance: 0.83d,
                        FailureResistance: 0.82d,
                        HasActiveIssue: true,
                        IssueSeverity: 0.66d)
                }
            });

        var baselineProfile = Assert.Single(bridge.Build(DriverSimulationTestData.CreateContext(baselineEntrant)).Entrants);
        var stressedProfile = Assert.Single(bridge.Build(DriverSimulationTestData.CreateContext(stressedEntrant)).Entrants);

        Assert.True(stressedProfile.Modifiers.SetupExtraction < baselineProfile.Modifiers.SetupExtraction);
        Assert.True(stressedProfile.Modifiers.ReliabilityBuffer < baselineProfile.Modifiers.ReliabilityBuffer);
        Assert.True(stressedProfile.SessionPace.RacePace < baselineProfile.SessionPace.RacePace);
        Assert.True(stressedProfile.SessionPace.DeratingExposure > baselineProfile.SessionPace.DeratingExposure);
        Assert.Equal(
            baselineEntrant.DriverFoundation.Driver.ProfileTruth,
            stressedProfile.Entrant.DriverFoundation.Driver.ProfileTruth);
    }
}
