using GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;

namespace GrandPrixTycoon.Tests.Unit.Game.RaceWeekend.DriverModel;

public sealed class DriverSimulationPipelineOrderTests
{
    [Fact]
    public void ExecuteMinisector_RecordsCanonicalStageOrder()
    {
        var pipeline = new DriverSimulationPipeline();

        var result = pipeline.ExecuteMinisector(DriverSimulationTestData.CreateRequest());

        Assert.Equal(
            [
                DriverSimulationPipelineStage.LoadLocalTruthContext,
                DriverSimulationPipelineStage.DeriveSharedOutputs,
                DriverSimulationPipelineStage.FoldMentalRuntimeInfluence,
                DriverSimulationPipelineStage.ResolveWetLayer,
                DriverSimulationPipelineStage.AssembleFinalTireInput,
                DriverSimulationPipelineStage.UpdateTireTruth,
                DriverSimulationPipelineStage.ResolveBaselineLocalPaceMistakeExposure,
                DriverSimulationPipelineStage.EvaluateRacecraftTriggers,
                DriverSimulationPipelineStage.ResolveRacecraft,
                DriverSimulationPipelineStage.ApplyImmediateLocalConsequences,
                DriverSimulationPipelineStage.EmitProcessMentalTriggers,
                DriverSimulationPipelineStage.FinalizeMinisector
            ],
            result.ExecutionTrace.Select(x => x.Stage).ToList());
    }
}
