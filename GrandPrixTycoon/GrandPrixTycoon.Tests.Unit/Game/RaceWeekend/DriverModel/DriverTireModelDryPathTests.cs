using GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Tests.Unit.Game.RaceWeekend.DriverModel;

public sealed class DriverTireModelDryPathTests
{
    private readonly PlaceholderTireModelStage _stage = new();

    [Fact]
    public void Update_EntryStressBiasesTheFrontAxleMoreThanTheRear()
    {
        var input = CreateInput(
            MinisectorPhase.Entry,
            MinisectorSpeedClass.High,
            new DriverTireInteractionInput(0.86d, 0.28d, 0.12d, 0.48d, 0.35d));

        var result = _stage.Update(input);

        Assert.True(result.FrontAxle.SurfaceTemperatureC > result.RearAxle.SurfaceTemperatureC);
        Assert.True(result.FrontAxle.WearFraction > result.RearAxle.WearFraction);
        Assert.True(result.EntrySupportFactor < result.ExitSupportFactor);
    }

    [Fact]
    public void Update_ExitTractionStressBiasesTheRearAxleMoreThanTheFront()
    {
        var input = CreateInput(
            MinisectorPhase.Exit,
            MinisectorSpeedClass.Low,
            new DriverTireInteractionInput(0.20d, 0.18d, 0.92d, 0.42d, 0.25d));

        var result = _stage.Update(input);

        Assert.True(result.RearAxle.SurfaceTemperatureC > result.FrontAxle.SurfaceTemperatureC);
        Assert.True(result.RearAxle.WearFraction > result.FrontAxle.WearFraction);
        Assert.True(result.ExitSupportFactor < result.EntrySupportFactor);
    }

    [Fact]
    public void Update_HigherDemandProducesCoherentTireConsequences()
    {
        var lowDemand = _stage.Update(CreateInput(
            MinisectorPhase.Apex,
            MinisectorSpeedClass.Medium,
            new DriverTireInteractionInput(0.20d, 0.25d, 0.22d, 0.74d, 0.60d)));
        var highDemand = _stage.Update(CreateInput(
            MinisectorPhase.Apex,
            MinisectorSpeedClass.Medium,
            new DriverTireInteractionInput(0.62d, 0.78d, 0.66d, 0.30d, 0.25d)));

        Assert.True(highDemand.FrontAxle.WearFraction > lowDemand.FrontAxle.WearFraction);
        Assert.True(highDemand.RearAxle.WearFraction > lowDemand.RearAxle.WearFraction);
        Assert.True(highDemand.ApexSupportFactor < lowDemand.ApexSupportFactor);
        Assert.True(highDemand.StabilityExposureFactor > lowDemand.StabilityExposureFactor);
    }

    [Fact]
    public void Update_DegradedStartingStateReducesSupportAndRemainsDeterministic()
    {
        var degradedState = DriverSimulationPlaceholderDefaults.BuildNeutralTireState() with
        {
            FrontAxle = new AxleTireState(0.46d, 124d, 106d, 0.14d, 0.12d, 0.02d, 0.04d, 0.34d),
            RearAxle = new AxleTireState(0.41d, 121d, 103d, 0.10d, 0.11d, 0.02d, 0.01d, 0.30d)
        };

        var degradedInput = CreateInput(
            MinisectorPhase.Straight,
            MinisectorSpeedClass.High,
            new DriverTireInteractionInput(0.18d, 0.12d, 0.20d, 0.58d, 0.40d),
            degradedState);
        var first = _stage.Update(degradedInput);
        var second = _stage.Update(degradedInput);
        var fresh = _stage.Update(CreateInput(
            MinisectorPhase.Straight,
            MinisectorSpeedClass.High,
            new DriverTireInteractionInput(0.18d, 0.12d, 0.20d, 0.58d, 0.40d)));

        Assert.Equal(first, second);
        Assert.True(first.EntrySupportFactor < fresh.EntrySupportFactor);
        Assert.True(first.ExitSupportFactor < fresh.ExitSupportFactor);
        Assert.True(first.StabilityExposureFactor > fresh.StabilityExposureFactor);
    }

    private static TireModelInput CreateInput(
        MinisectorPhase phase,
        MinisectorSpeedClass speedClass,
        DriverTireInteractionInput driverInteractionInput,
        TireSetState? tireSetState = null)
    {
        var currentState = tireSetState ?? DriverSimulationPlaceholderDefaults.BuildNeutralTireState();
        var effectiveMass = 798d + 38d;
        var totalLoad = effectiveMass * 9.81d;
        var frontShare = phase == MinisectorPhase.Entry ? 0.56d : phase == MinisectorPhase.Exit ? 0.45d : 0.50d;

        return new TireModelInput(
            CurrentState: currentState,
            Compound: DriverSimulationPlaceholderDefaults.BuildNeutralTireCompound(),
            Phase: phase,
            SpeedClass: speedClass,
            MinisectorLengthMeters: phase == MinisectorPhase.Straight ? 260d : 180d,
            DeltaTimeSeconds: phase == MinisectorPhase.Straight ? 4.0d : 3.2d,
            LapNumber: 3,
            AmbientTempC: 23d,
            TrackTempC: 34d,
            TrackRubberFraction: 0.6d,
            SurfaceWetnessFraction: 0d,
            StandingWaterFraction: 0d,
            CarMassKg: 798d,
            FuelMassKg: 38d,
            FrontAxleLoadN: totalLoad * frontShare,
            RearAxleLoadN: totalLoad * (1d - frontShare),
            BrakeDemandFraction: phase == MinisectorPhase.Entry ? 0.84d : phase == MinisectorPhase.Apex ? 0.16d : 0.05d,
            LateralDemandFraction: phase == MinisectorPhase.Apex ? 0.72d : phase == MinisectorPhase.Entry ? 0.24d : 0.18d,
            TractionDemandFraction: phase == MinisectorPhase.Exit ? 0.82d : phase == MinisectorPhase.Straight ? 0.38d : 0.12d,
            DriverInteractionInput: driverInteractionInput);
    }
}
