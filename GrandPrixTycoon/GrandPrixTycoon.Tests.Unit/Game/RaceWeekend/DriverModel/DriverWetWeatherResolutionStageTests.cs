using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Tests.Unit.Game.RaceWeekend.DriverModel;

public sealed class DriverWetWeatherResolutionStageTests
{
    private readonly PlaceholderSharedDriverDerivationStage _sharedStage = new();
    private readonly DeterministicWetWeatherResolutionStage _wetStage = new();

    [Fact]
    public void Resolve_DryContextRemainsCompatible()
    {
        var input = CreateInput(
            MinisectorPhase.Entry,
            MinisectorSpeedClass.Medium,
            DriverSimulationPlaceholderDefaults.BuildNeutralWeatherTrackState());
        var shared = _sharedStage.Derive(input);

        var result = _wetStage.Resolve(input, shared);

        Assert.Equal(shared, result.AdjustedDriverOutputs.ToDriverDerivedOutputs());
        Assert.Equal(0d, result.WeatherGripContext.WetApplicabilityFactor);
        Assert.Equal(1d, result.TireInterface.EntrySlipModifier);
        Assert.Equal(1d, result.TireInterface.ApexScrubModifier);
        Assert.Equal(1d, result.TireInterface.ExitTractionSlipModifier);
        Assert.Equal(1d, result.TireInterface.SupportLossFactor);
        Assert.Equal(0d, result.MentalHooks.VisibilityStressSignal);
    }

    [Fact]
    public void Resolve_WetContextChangesExecutionMistakeAndTireOutputs()
    {
        var weather = DriverSimulationPlaceholderDefaults.BuildNeutralWeatherTrackState() with
        {
            SurfaceWetnessFraction = 0.72d,
            StandingWaterFraction = 0.24d,
            VisibilityFraction = 0.70d,
            SurfaceStateClass = SurfaceStateClass.Wet
        };
        var input = CreateInput(MinisectorPhase.Entry, MinisectorSpeedClass.High, weather);
        var shared = _sharedStage.Derive(input);

        var result = _wetStage.Resolve(input, shared);

        Assert.True(result.WeatherGripContext.WetApplicabilityFactor > 0.5d);
        Assert.True(
            result.AdjustedDriverOutputs.PhaseExecution.EntryExecutionQuality <
            shared.PhaseExecution.EntryExecutionQuality);
        Assert.True(
            result.AdjustedDriverOutputs.MistakeExposure.SmallMistakeTendencyEntry >
            shared.MistakeExposure.SmallMistakeTendencyEntry);
        Assert.True(
            result.AdjustedDriverOutputs.BalanceInteraction.EntryBalanceMismatchTolerance <
            shared.BalanceInteraction.EntryBalanceMismatchTolerance);
        Assert.True(
            result.AdjustedDriverOutputs.TireInteraction.EntrySlipDemand >
            shared.TireInteraction.EntrySlipDemand);
        Assert.True(result.TireInterface.EntrySlipModifier > 1d);
        Assert.True(result.TireInterface.SupportLossFactor < 1d);
        Assert.True(result.MentalHooks.ConfidenceStrainSignal > 0d);
        Assert.True(result.RacecraftContext.OvertakeWindowCompressionFactor > 1d);
    }

    [Fact]
    public void ExecuteMinisector_WetPenaltiesArePhaseAndSpeedSensitive()
    {
        var pipeline = new DriverSimulationPipeline();
        var dryEntrant = DriverSimulationTestData.CreateEntrant();
        var wetEntrant = dryEntrant.WithDriverFoundation(
            dryEntrant.DriverFoundation with
            {
                ExternalContextRefs = dryEntrant.DriverFoundation.ExternalContextRefs with
                {
                    WeatherTrackState = DriverSimulationPlaceholderDefaults.BuildNeutralWeatherTrackState() with
                    {
                        SurfaceWetnessFraction = 0.78d,
                        StandingWaterFraction = 0.30d,
                        VisibilityFraction = 0.66d,
                        SurfaceStateClass = SurfaceStateClass.StandingWater
                    }
                }
            });

        var dryEntryLow = pipeline.ExecuteMinisector(CreateRequest(dryEntrant, MinisectorPhase.Entry, MinisectorSpeedClass.Low));
        var wetEntryLow = pipeline.ExecuteMinisector(CreateRequest(wetEntrant, MinisectorPhase.Entry, MinisectorSpeedClass.Low));
        var dryEntryHigh = pipeline.ExecuteMinisector(CreateRequest(dryEntrant, MinisectorPhase.Entry, MinisectorSpeedClass.High));
        var wetEntryHigh = pipeline.ExecuteMinisector(CreateRequest(wetEntrant, MinisectorPhase.Entry, MinisectorSpeedClass.High));
        var dryApexMedium = pipeline.ExecuteMinisector(CreateRequest(dryEntrant, MinisectorPhase.Apex, MinisectorSpeedClass.Medium));
        var wetApexMedium = pipeline.ExecuteMinisector(CreateRequest(wetEntrant, MinisectorPhase.Apex, MinisectorSpeedClass.Medium));
        var dryExitMedium = pipeline.ExecuteMinisector(CreateRequest(dryEntrant, MinisectorPhase.Exit, MinisectorSpeedClass.Medium));
        var wetExitMedium = pipeline.ExecuteMinisector(CreateRequest(wetEntrant, MinisectorPhase.Exit, MinisectorSpeedClass.Medium));

        var entryLowPenalty =
            dryEntryLow.BaselinePerformanceOutput.ActivePhaseExecutionQuality -
            wetEntryLow.BaselinePerformanceOutput.ActivePhaseExecutionQuality;
        var entryHighPenalty =
            dryEntryHigh.BaselinePerformanceOutput.ActivePhaseExecutionQuality -
            wetEntryHigh.BaselinePerformanceOutput.ActivePhaseExecutionQuality;
        var apexPenalty =
            dryApexMedium.BaselinePerformanceOutput.ActivePhaseExecutionQuality -
            wetApexMedium.BaselinePerformanceOutput.ActivePhaseExecutionQuality;
        var exitPenalty =
            dryExitMedium.BaselinePerformanceOutput.ActivePhaseExecutionQuality -
            wetExitMedium.BaselinePerformanceOutput.ActivePhaseExecutionQuality;

        Assert.True(entryHighPenalty > entryLowPenalty);
        Assert.True(entryHighPenalty > apexPenalty);
        Assert.True(exitPenalty > 0d);
        Assert.True(
            wetExitMedium.TireModelInput.DriverInteractionInput.ExitTractionSlipDemand >
            dryExitMedium.TireModelInput.DriverInteractionInput.ExitTractionSlipDemand);
        Assert.True(
            wetEntryHigh.BaselinePerformanceOutput.MistakeExposureFactor >
            dryEntryHigh.BaselinePerformanceOutput.MistakeExposureFactor);
    }

    private static DriverMinisectorExecutionRequest CreateRequest(
        SimulationEntrant entrant,
        MinisectorPhase phase,
        MinisectorSpeedClass speedClass) =>
        DriverSimulationTestData.CreateRequest(
            entrant,
            new MinisectorDefinition(
                phase,
                speedClass,
                Weight: 0.33d,
                TireStress: 0.09d,
                ReliabilityStress: 0.08d,
                EnergyRelevance: 0.03d));

    private static DriverDerivationInput CreateInput(
        MinisectorPhase phase,
        MinisectorSpeedClass speedClass,
        WeatherTrackState weatherTrackState)
    {
        var foundation = DriverSimulationTestData.CreateFoundation() with
        {
            ExternalContextRefs = DriverSimulationTestData.CreateFoundation().ExternalContextRefs with
            {
                WeatherTrackState = weatherTrackState
            }
        };

        return new DriverDerivationInput(
            foundation.Driver.ProfileTruth,
            foundation.Driver.DynamicState,
            foundation.Driver.FamiliarityState,
            foundation.Driver.RelationshipState,
            foundation.ExternalContextRefs.VehiclePerformanceState,
            foundation.ExternalContextRefs.SetupBalanceState,
            foundation.TireState,
            foundation.ExternalContextRefs.TireCompoundDefinition,
            foundation.ExternalContextRefs.WeatherTrackState,
            foundation.ExternalContextRefs.SessionContext,
            new LapContext(1, FuelMassKg: 28d, TrafficDensity: 0.15d),
            new MinisectorContext(phase, speedClass, 180d, 3.2d, 0),
            foundation.ExternalContextRefs.DrivingIntentContext);
    }
}
