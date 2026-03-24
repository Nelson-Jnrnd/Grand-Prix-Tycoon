using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Tests.Unit.Game.RaceWeekend.DriverModel;

public sealed class DriverSetupAndReliabilityPropagationTests
{
    [Fact]
    public void Create_FactorySeedsNonNeutralSetupAndReliabilityContext()
    {
        var factory = new DriverPerformanceProfileFactory();
        var weekend = DriverSimulationTestData.CreateWeekend(DriverSimulationTestData.CreateEntry());
        var foundation = factory.Create(
            Guid.Parse("22222222-2222-2222-2222-222222222222"),
            weekend,
            "f1",
            DriverSimulationTestData.CreateTrackProfile(),
            DriverSimulationTestData.CreateSeriesProfile(),
            DriverSimulationTestData.CreateDriverInfo(),
            teamId: 12,
            teamName: "Test Team",
            DriverSimulationTestData.CreateSnapshot(setupWindow: 72, reliability: 57));

        var setup = foundation.ExternalContextRefs.SetupBalanceState;
        var reliability = foundation.ExternalContextRefs.VehiclePerformanceState;

        Assert.NotEqual(1d, setup.GlobalExtraction);
        Assert.NotEqual(1d, setup.Consistency);
        Assert.NotNull(setup.MinisectorOffsets);
        Assert.NotEmpty(setup.MinisectorOffsets!);
        Assert.Contains(setup.MinisectorOffsets!.Values, value => Math.Abs(value) > 0.01d);
        Assert.True(
            Math.Abs(setup.EntryBalanceMismatch) > 0.01d ||
            Math.Abs(setup.ApexBalanceMismatch) > 0.01d ||
            Math.Abs(setup.ExitBalanceMismatch) > 0.01d);
        Assert.NotEqual(1d, reliability.ReliabilityBuffer);
        Assert.NotEqual(1d, reliability.DeratingResistance);
        Assert.NotEqual(1d, reliability.FailureResistance);
        Assert.Equal(0d, foundation.ExternalContextRefs.WeatherTrackState.SurfaceWetnessFraction);
        Assert.Equal(SurfaceStateClass.Dry, foundation.ExternalContextRefs.WeatherTrackState.SurfaceStateClass);
    }

    [Fact]
    public void ExecuteMinisector_SetupMismatchAffectsRuntimeWithoutMutatingTruth()
    {
        var pipeline = new DriverSimulationPipeline();
        var neutralEntrant = DriverSimulationTestData.CreateEntrant();
        var truthBefore = neutralEntrant.DriverFoundation.Driver.ProfileTruth;
        var mismatchedEntrant = neutralEntrant.WithDriverFoundation(
            neutralEntrant.DriverFoundation with
            {
                ExternalContextRefs = neutralEntrant.DriverFoundation.ExternalContextRefs with
                {
                    SetupBalanceState = DriverSimulationPlaceholderDefaults.BuildNeutralSetupBalanceState(
                        new Dictionary<MinisectorKey, double>
                        {
                            [new(MinisectorPhase.Exit, MinisectorSpeedClass.Medium)] = -2.8d
                        }) with
                        {
                            GlobalExtraction = 0.95d,
                            Consistency = 0.96d,
                            EntryBalanceMismatch = 0.25d,
                            ApexBalanceMismatch = 0.48d,
                            ExitBalanceMismatch = 0.78d
                        }
                }
            });

        var request = DriverSimulationTestData.CreateRequest(
            minisector: new MinisectorDefinition(
                MinisectorPhase.Exit,
                MinisectorSpeedClass.Medium,
                Weight: 0.34d,
                TireStress: 0.08d,
                ReliabilityStress: 0.06d,
                EnergyRelevance: 0.04d));

        var neutral = pipeline.ExecuteMinisector(request with { Entrant = neutralEntrant });
        var mismatch = pipeline.ExecuteMinisector(request with { Entrant = mismatchedEntrant });

        Assert.True(
            mismatch.FinalDerivedOutputs.BalanceInteraction.ExitBalanceMismatchTolerance <
            neutral.FinalDerivedOutputs.BalanceInteraction.ExitBalanceMismatchTolerance);
        Assert.True(mismatch.BaselinePerformanceOutput.SetupExtraction < neutral.BaselinePerformanceOutput.SetupExtraction);
        Assert.True(
            mismatch.TireModelInput.DriverInteractionInput.ExitTractionSlipDemand >
            neutral.TireModelInput.DriverInteractionInput.ExitTractionSlipDemand);
        Assert.True(mismatch.BaselinePerformanceOutput.MistakeExposureFactor > neutral.BaselinePerformanceOutput.MistakeExposureFactor);
        Assert.True(
            mismatch.FinalDerivedOutputs.RacecraftBase.AttackDecisionQuality <
            neutral.FinalDerivedOutputs.RacecraftBase.AttackDecisionQuality);
        Assert.Equal(truthBefore, mismatch.UpdatedEntrant.DriverFoundation.Driver.ProfileTruth);
    }

    [Fact]
    public void ExecuteMinisector_ActiveIssueContextAffectsLocalRuntimeWithoutMutatingTruth()
    {
        var pipeline = new DriverSimulationPipeline();
        var neutralEntrant = DriverSimulationTestData.CreateEntrant();
        var truthBefore = neutralEntrant.DriverFoundation.Driver.ProfileTruth;
        var issueEntrant = neutralEntrant.WithDriverFoundation(
            neutralEntrant.DriverFoundation with
            {
                ExternalContextRefs = neutralEntrant.DriverFoundation.ExternalContextRefs with
                {
                    VehiclePerformanceState = new VehiclePerformanceState(
                        ReliabilityBuffer: 0.84d,
                        DeratingResistance: 0.82d,
                        FailureResistance: 0.80d,
                        HasActiveIssue: true,
                        IssueSeverity: 0.72d)
                }
            });

        var request = DriverSimulationTestData.CreateRequest(
            minisector: new MinisectorDefinition(
                MinisectorPhase.Exit,
                MinisectorSpeedClass.High,
                Weight: 0.32d,
                TireStress: 0.07d,
                ReliabilityStress: 0.18d,
                EnergyRelevance: 0.06d));

        var neutral = pipeline.ExecuteMinisector(request with { Entrant = neutralEntrant });
        var issue = pipeline.ExecuteMinisector(request with { Entrant = issueEntrant });

        Assert.True(issue.BaselinePerformanceOutput.ActivePhaseExecutionQuality < neutral.BaselinePerformanceOutput.ActivePhaseExecutionQuality);
        Assert.True(issue.BaselinePerformanceOutput.MistakeExposureFactor > neutral.BaselinePerformanceOutput.MistakeExposureFactor);
        Assert.True(issue.BaselinePerformanceOutput.ReliabilityBuffer < neutral.BaselinePerformanceOutput.ReliabilityBuffer);
        Assert.True(issue.TireModelInput.DriverInteractionInput.PreservationIntent > neutral.TireModelInput.DriverInteractionInput.PreservationIntent);
        Assert.True(
            issue.FinalDerivedOutputs.RacecraftBase.DefenseStabilityQuality <
            neutral.FinalDerivedOutputs.RacecraftBase.DefenseStabilityQuality);
        Assert.Equal(truthBefore, issue.UpdatedEntrant.DriverFoundation.Driver.ProfileTruth);
    }
}
