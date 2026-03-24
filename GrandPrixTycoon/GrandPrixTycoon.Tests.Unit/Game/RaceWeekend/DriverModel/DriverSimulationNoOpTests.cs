using GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Tests.Unit.Game.RaceWeekend.DriverModel;

public sealed class DriverSimulationNoOpTests
{
    [Fact]
    public void ExecuteMinisector_DryNoOp_IsDeterministicWithoutWritingTruth()
    {
        var pipeline = new DriverSimulationPipeline();
        var request = DriverSimulationTestData.CreateRequest();
        var originalTruth = request.Entrant.DriverFoundation.Driver.ProfileTruth;
        var originalDistance = request.Entrant.DriverFoundation.TireState.DistanceKmOnSet;

        var first = pipeline.ExecuteMinisector(request);
        var second = pipeline.ExecuteMinisector(request);

        Assert.Equal(first.FinalDerivedOutputs, second.FinalDerivedOutputs);
        Assert.Equal(first.BaselinePerformanceOutput, second.BaselinePerformanceOutput);
        Assert.Equal(first.ImmediateConsequenceOutput, second.ImmediateConsequenceOutput);
        Assert.Equal(originalTruth, first.UpdatedEntrant.DriverFoundation.Driver.ProfileTruth);
        Assert.NotEqual(
            first.UpdatedEntrant.DriverFoundation.BeliefEstimateState.EstimatedEntryExecution,
            request.Entrant.DriverFoundation.BeliefEstimateState.EstimatedEntryExecution);
        Assert.True(first.UpdatedEntrant.DriverFoundation.TireState.DistanceKmOnSet > originalDistance);
    }

    [Fact]
    public void ExecuteMinisector_DryRequestKeepsWetNeutralAndLeavesRacecraftDormantWithoutContext()
    {
        var pipeline = new DriverSimulationPipeline();

        var result = pipeline.ExecuteMinisector(DriverSimulationTestData.CreateRequest());

        Assert.InRange(result.MentalRuntimeInfluenceOutputs.DeliveryRealizationFactor, 0.85d, 1.05d);
        Assert.Equal(0d, result.WetWeatherBehaviorOutput.WeatherGripContext.WetApplicabilityFactor);
        Assert.NotEqual(1.0, result.TireModelOutput.EntrySupportFactor);
        Assert.True(result.TireModelOutput.FrontAxle.WearFraction > 0d || result.TireModelOutput.RearAxle.WearFraction > 0d);
        Assert.Equal(DriverEventTriggerType.None, result.RacecraftEvaluation.TriggerType);
        Assert.Equal(RacecraftOutcomeState.NoResolution, result.RacecraftResolutionOutput.OutcomeState);
        Assert.True(result.MentalStateTransitionOutput.UpdatedDynamicState.ConfidenceState.ConfidenceLevel > 0d);
    }
}
