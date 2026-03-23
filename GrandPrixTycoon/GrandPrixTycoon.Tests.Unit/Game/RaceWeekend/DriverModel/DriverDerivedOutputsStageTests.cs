using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Tests.Unit.Game.RaceWeekend.DriverModel;

public sealed class DriverDerivedOutputsStageTests
{
    private readonly PlaceholderSharedDriverDerivationStage _stage = new();

    [Fact]
    public void Derive_RespondsToPhaseAndSpeedClassContext()
    {
        var lowSpeedEntry = _stage.Derive(CreateInput(MinisectorPhase.Entry, MinisectorSpeedClass.Low));
        var highSpeedEntry = _stage.Derive(CreateInput(MinisectorPhase.Entry, MinisectorSpeedClass.High));
        var highSpeedApex = _stage.Derive(CreateInput(MinisectorPhase.Apex, MinisectorSpeedClass.High));

        Assert.NotEqual(lowSpeedEntry.PhaseExecution.EntryExecutionQuality, highSpeedEntry.PhaseExecution.EntryExecutionQuality);
        Assert.NotEqual(lowSpeedEntry.MistakeExposure.SmallMistakeTendencyEntry, highSpeedEntry.MistakeExposure.SmallMistakeTendencyEntry);
        Assert.NotEqual(highSpeedEntry.MistakeExposure.SmallMistakeTendencyEntry, highSpeedApex.MistakeExposure.SmallMistakeTendencyEntry);
        Assert.NotEqual(highSpeedEntry.TireInteraction.ApexScrubDemand, highSpeedApex.TireInteraction.ApexScrubDemand);
    }

    [Fact]
    public void Derive_BetterTruthImprovesExecutionAndReducesMistakeExposure()
    {
        var baseFoundation = DriverSimulationTestData.CreateFoundation();
        var strongerFoundation = baseFoundation with
        {
            Driver = baseFoundation.Driver with
            {
                ProfileTruth = baseFoundation.Driver.ProfileTruth with
                {
                    PaceProfile = new DriverPaceProfile(82d, 81d, 83d, 80d),
                    ExecutionDescriptors = new DriverExecutionDescriptorProfile(80d, 79d, 77d),
                    MentalDescriptors = new DriverMentalDescriptorProfile(80d, 79d, 72d, 78d)
                }
            }
        };

        var weakerFoundation = baseFoundation with
        {
            Driver = baseFoundation.Driver with
            {
                ProfileTruth = baseFoundation.Driver.ProfileTruth with
                {
                    PaceProfile = new DriverPaceProfile(48d, 47d, 49d, 50d),
                    ExecutionDescriptors = new DriverExecutionDescriptorProfile(42d, 40d, 41d),
                    MentalDescriptors = new DriverMentalDescriptorProfile(44d, 43d, 46d, 42d)
                }
            }
        };

        var stronger = _stage.Derive(CreateInput(MinisectorPhase.Exit, MinisectorSpeedClass.Medium, strongerFoundation));
        var weaker = _stage.Derive(CreateInput(MinisectorPhase.Exit, MinisectorSpeedClass.Medium, weakerFoundation));

        Assert.True(stronger.PhaseExecution.ExitExecutionQuality > weaker.PhaseExecution.ExitExecutionQuality);
        Assert.True(stronger.MistakeExposure.SmallMistakeTendencyExit < weaker.MistakeExposure.SmallMistakeTendencyExit);
        Assert.True(stronger.MistakeExposure.LargeMistakeEscalationExit < weaker.MistakeExposure.LargeMistakeEscalationExit);
        Assert.True(stronger.RacecraftBase.AttackDecisionQuality > weaker.RacecraftBase.AttackDecisionQuality);
    }

    [Fact]
    public void Derive_MismatchChangesToleranceDemandAndExposureInTheActivePhase()
    {
        var lowMismatchSetup = DriverSimulationPlaceholderDefaults.BuildNeutralSetupBalanceState() with
        {
            ExitBalanceMismatch = 0.08d
        };
        var highMismatchSetup = DriverSimulationPlaceholderDefaults.BuildNeutralSetupBalanceState() with
        {
            ExitBalanceMismatch = 0.78d
        };

        var lowMismatch = _stage.Derive(CreateInput(MinisectorPhase.Exit, MinisectorSpeedClass.Low, setupBalanceState: lowMismatchSetup));
        var highMismatch = _stage.Derive(CreateInput(MinisectorPhase.Exit, MinisectorSpeedClass.Low, setupBalanceState: highMismatchSetup));

        Assert.True(highMismatch.BalanceInteraction.ExitBalanceMismatchTolerance < lowMismatch.BalanceInteraction.ExitBalanceMismatchTolerance);
        Assert.True(highMismatch.TireInteraction.ExitTractionSlipDemand > lowMismatch.TireInteraction.ExitTractionSlipDemand);
        Assert.True(highMismatch.MistakeExposure.SmallMistakeTendencyExit > lowMismatch.MistakeExposure.SmallMistakeTendencyExit);
    }

    private static DriverDerivationInput CreateInput(
        MinisectorPhase phase,
        MinisectorSpeedClass speedClass,
        DriverSimulationFoundation? foundation = null,
        SetupBalanceState? setupBalanceState = null,
        TireSetState? tireSetState = null)
    {
        var currentFoundation = foundation ?? DriverSimulationTestData.CreateFoundation();
        var setup = setupBalanceState ?? currentFoundation.ExternalContextRefs.SetupBalanceState;
        var tireState = tireSetState ?? currentFoundation.TireState;

        return new DriverDerivationInput(
            currentFoundation.Driver.ProfileTruth,
            currentFoundation.Driver.DynamicState,
            currentFoundation.Driver.FamiliarityState,
            currentFoundation.Driver.RelationshipState,
            currentFoundation.ExternalContextRefs.VehiclePerformanceState,
            setup,
            tireState,
            currentFoundation.ExternalContextRefs.TireCompoundDefinition,
            currentFoundation.ExternalContextRefs.WeatherTrackState,
            currentFoundation.ExternalContextRefs.SessionContext,
            new LapContext(1, FuelMassKg: 35d, TrafficDensity: 0.2d),
            new MinisectorContext(phase, speedClass, 180d, 3.4d, 0),
            currentFoundation.ExternalContextRefs.DrivingIntentContext);
    }
}
