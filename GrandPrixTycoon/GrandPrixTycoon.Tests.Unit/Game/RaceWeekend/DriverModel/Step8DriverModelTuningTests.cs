using System.Reflection;
using System.Text.Json.Nodes;
using GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;

namespace GrandPrixTycoon.Tests.Unit.Game.RaceWeekend.DriverModel;

public sealed class Step8DriverModelTuningTests
{
    [Fact]
    public void ResolveOrDefault_NullOrInvalidJson_FallsBackToShippedDefaults()
    {
        var expected = Step8DriverModelTuningJson.Serialize(Step8DriverModelTuningDefaults.Current);

        var fromNull = Step8DriverModelTuningJson.ResolveOrDefault(null);
        var fromInvalid = Step8DriverModelTuningJson.ResolveOrDefault("{ not valid json");

        Assert.Equal(expected, Step8DriverModelTuningJson.Serialize(fromNull));
        Assert.Equal(expected, Step8DriverModelTuningJson.Serialize(fromInvalid));
    }

    [Fact]
    public void Parse_NormalizesBoundedRangesAndThresholdFloors()
    {
        var node = JsonNode.Parse(Step8DriverModelTuningJson.Serialize(Step8DriverModelTuningDefaults.Current))!.AsObject();
        node["profileSeeding"]!["paceRange"]!["min"] = 120d;
        node["profileSeeding"]!["paceRange"]!["max"] = -5d;
        node["profileSeeding"]!["defaultDriverState"]!["beliefEstimateConfidence"] = 5d;
        node["observability"]!["numericWidgetsMinimumItems"] = 0;
        node["observability"]!["reportingSparseRacecraftThreshold"] = -4;

        var parsed = Step8DriverModelTuningJson.Parse(node.ToJsonString());

        Assert.Equal(99d, parsed.ProfileSeeding.PaceRange.Min);
        Assert.Equal(99d, parsed.ProfileSeeding.PaceRange.Max);
        Assert.Equal(1, parsed.Observability.NumericWidgetsMinimumItems);
        Assert.Equal(1, parsed.Observability.ReportingSparseRacecraftThreshold);
        Assert.Equal(1d, parsed.ProfileSeeding.DefaultDriverState.BeliefEstimateConfidence);
    }

    [Fact]
    public void ShippedJsonResource_MatchesValidatedCodeDefaults()
    {
        var shippedJson = File.ReadAllText(GetShippedTuningPath());
        var shipped = Step8DriverModelTuningJson.Parse(shippedJson);

        Assert.Equal(
            Step8DriverModelTuningJson.Serialize(Step8DriverModelTuningDefaults.Current),
            Step8DriverModelTuningJson.Serialize(shipped));
    }

    [Fact]
    public void CustomTuning_DoesNotAlterCanonicalPipelineStageOrder()
    {
        var tuning = Step8DriverModelTuningDefaults.Current with
        {
            DryModel = Step8DriverModelTuningDefaults.Current.DryModel with
            {
                SetupStressBurdenWeight = 0.41d,
                ReliabilityBaseIssueWeight = 0.19d
            },
            Observability = Step8DriverModelTuningDefaults.Current.Observability with
            {
                SetupVisibilityConfidenceThreshold = 0.52d
            }
        };
        var pipeline = CreatePipeline(tuning);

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
            result.ExecutionTrace.Select(entry => entry.Stage).ToList());
    }

    [Fact]
    public void DefaultPipeline_UsesRenamedDeterministicProductionStages()
    {
        var pipeline = new DriverSimulationPipeline();
        var fields = typeof(DriverSimulationPipeline)
            .GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .ToDictionary(field => field.Name, field => field.GetValue(pipeline)?.GetType());

        Assert.Equal(typeof(DeterministicSharedDriverDerivationStage), fields["_sharedDriverDerivationStage"]);
        Assert.Equal(typeof(DeterministicMentalRuntimeInfluenceStage), fields["_mentalRuntimeInfluenceStage"]);
        Assert.Equal(typeof(DeterministicWetWeatherResolutionStage), fields["_wetWeatherResolutionStage"]);
        Assert.Equal(typeof(DeterministicTireInputAssemblyStage), fields["_tireInputAssemblyStage"]);
        Assert.Equal(typeof(DeterministicTireModelStage), fields["_tireModelStage"]);
        Assert.Equal(typeof(DeterministicBaselineDriverPerformanceStage), fields["_baselineDriverPerformanceStage"]);
        Assert.Equal(typeof(DeterministicRacecraftTriggerStage), fields["_racecraftTriggerStage"]);
        Assert.Equal(typeof(DeterministicRacecraftResolutionStage), fields["_racecraftResolutionStage"]);
        Assert.Equal(typeof(DeterministicImmediateDriverConsequenceStage), fields["_immediateDriverConsequenceStage"]);
        Assert.Equal(typeof(DeterministicMentalTransitionStage), fields["_mentalTransitionStage"]);
    }

    private static DriverSimulationPipeline CreatePipeline(Step8DriverModelTuning tuning) =>
        new(
            new DeterministicSharedDriverDerivationStage(tuning),
            new DeterministicMentalRuntimeInfluenceStage(tuning),
            new DeterministicWetWeatherResolutionStage(tuning),
            new DeterministicTireInputAssemblyStage(tuning),
            new DeterministicTireModelStage(),
            new DeterministicBaselineDriverPerformanceStage(tuning),
            new DeterministicRacecraftTriggerStage(tuning),
            new DeterministicRacecraftResolutionStage(tuning),
            new DeterministicImmediateDriverConsequenceStage(tuning),
            new DeterministicMentalTransitionStage(tuning));

    private static string GetShippedTuningPath()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "GrandPrixTycoon.App", "Resources", "Raw", "data", "simulation", "step8-driver-model-tuning.json");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new FileNotFoundException("Unable to locate the shipped Step 8 driver-model tuning JSON resource.");
    }
}
