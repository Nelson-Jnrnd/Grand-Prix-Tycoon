using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;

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
}
