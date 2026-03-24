using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;
using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Tests.Unit.Game.RaceWeekend.DriverModel;

public sealed class Step8SessionRaceStateOwnerTests
{
    private readonly DriverSimulationPipeline _pipeline = new();

    [Fact]
    public void Owner_CarriesBattleContinuityAcrossMinisectors()
    {
        var actor = DriverSimulationTestData.CreateEntrant(driverPageId: 44, driverName: "Actor");
        var context = DriverSimulationTestData.CreateContext(
            [
                actor,
                DriverSimulationTestData.CreateEntrant(driverPageId: 45, driverName: "Rival A"),
                DriverSimulationTestData.CreateEntrant(driverPageId: 46, driverName: "Rival B"),
                DriverSimulationTestData.CreateEntrant(driverPageId: 47, driverName: "Rival C")
            ],
            weekendWeatherTruth: null);
        var fieldSnapshot = Step8SessionProjectionModel.BuildFieldSnapshot(context.Entrants, SessionType.FeatureRace);
        var owner = new Step8SessionRaceStateOwner(context, SessionType.FeatureRace, actor, fieldSnapshot);

        var firstStep = owner.BuildStepContext(actor, context.TrackProfile.Minisectors[2], minisectorIndex: 2);
        var firstResult = ExecuteOwnedMinisector(actor, context.TrackProfile.Minisectors[2], 2, firstStep);
        owner.ApplyResult(firstResult);

        var secondStep = owner.BuildStepContext(firstResult.UpdatedEntrant, context.TrackProfile.Minisectors[1], minisectorIndex: 1);

        Assert.Equal(DriverEventTriggerType.OvertakeAttempt, firstStep.RequestedTriggerType);
        Assert.True(secondStep.ContinuityContext.BattleIntensityCarryover > 0d);
        Assert.Equal(secondStep.ContinuityContext, secondStep.EventContext?.ContinuityContext);
        Assert.True(
            secondStep.ContinuityContext.ContestedOrderPersists ||
            secondStep.ContinuityContext.OngoingAttackWindow ||
            secondStep.ContinuityContext.BattleIntensityCarryover >= 0.12d);
    }

    [Fact]
    public void Owner_UsesBroaderNearbyFieldWindowForContinuity()
    {
        var actor = DriverSimulationTestData.CreateEntrant(driverPageId: 44, driverName: "Actor");
        var context = DriverSimulationTestData.CreateContext(
            [
                DriverSimulationTestData.CreateEntrant(driverPageId: 41, driverName: "Leader"),
                DriverSimulationTestData.CreateEntrant(driverPageId: 42, driverName: "Leader Two"),
                actor,
                DriverSimulationTestData.CreateEntrant(driverPageId: 45, driverName: "Threat One"),
                DriverSimulationTestData.CreateEntrant(driverPageId: 46, driverName: "Threat Two")
            ],
            weekendWeatherTruth: null);
        var fieldSnapshot = Step8SessionProjectionModel.BuildFieldSnapshot(context.Entrants, SessionType.FeatureRace);
        var owner = new Step8SessionRaceStateOwner(context, SessionType.FeatureRace, actor, fieldSnapshot);

        _ = owner.BuildStepContext(actor, context.TrackProfile.Minisectors[1], minisectorIndex: 1);
        var diagnostics = owner.BuildDiagnostics();

        Assert.True(diagnostics.StartupContext.NearbyEntrantKeys.Count >= 2);
        Assert.True(
            diagnostics.StartupContext.NearbyFieldContext.FrontWindow.Count +
            diagnostics.StartupContext.NearbyFieldContext.RearWindow.Count >= 2);
        Assert.True(diagnostics.StartupContext.StartupPackCompression >= 0d);
    }

    [Fact]
    public void Owner_CarriesTrafficPressureAcrossMinisectors()
    {
        var actor = CreateSlowEntrant(driverPageId: 44, driverName: "Traffic Actor");
        var context = DriverSimulationTestData.CreateContext(
            [
                actor,
                DriverSimulationTestData.CreateEntrant(driverPageId: 45, driverName: "Fast Rival"),
                DriverSimulationTestData.CreateEntrant(driverPageId: 46, driverName: "Fast Rival 2"),
                DriverSimulationTestData.CreateEntrant(driverPageId: 47, driverName: "Fast Rival 3")
            ],
            weekendWeatherTruth: null);
        var fieldSnapshot = Step8SessionProjectionModel.BuildFieldSnapshot(context.Entrants, SessionType.FeatureRace);
        var owner = new Step8SessionRaceStateOwner(context, SessionType.FeatureRace, actor, fieldSnapshot);

        var firstStep = owner.BuildStepContext(actor, context.TrackProfile.Minisectors[2], minisectorIndex: 2);
        var firstResult = ExecuteOwnedMinisector(actor, context.TrackProfile.Minisectors[2], 2, firstStep);
        owner.ApplyResult(firstResult);

        var secondStep = owner.BuildStepContext(firstResult.UpdatedEntrant, context.TrackProfile.Minisectors[2], minisectorIndex: 2);

        Assert.Equal(DriverEventTriggerType.TrafficInteraction, firstStep.RequestedTriggerType);
        Assert.True(secondStep.ContinuityContext.TrafficPressureCarryover > 0d);
        Assert.True(secondStep.ContinuityContext.ConsecutiveTrafficSamples >= 1);
        Assert.True(secondStep.LapContext.TrafficDensity >= firstStep.LapContext.TrafficDensity);
    }

    [Fact]
    public void Owner_CarriesIssueManagementContinuityAcrossMinisectors()
    {
        var actor = CreateIssueEntrant();
        var context = DriverSimulationTestData.CreateContext(
            [
                actor,
                DriverSimulationTestData.CreateEntrant(driverPageId: 45, driverName: "Healthy Rival"),
                DriverSimulationTestData.CreateEntrant(driverPageId: 46, driverName: "Healthy Rival 2")
            ],
            weekendWeatherTruth: null);
        var fieldSnapshot = Step8SessionProjectionModel.BuildFieldSnapshot(context.Entrants, SessionType.FeatureRace);
        var owner = new Step8SessionRaceStateOwner(context, SessionType.FeatureRace, actor, fieldSnapshot);

        var firstStep = owner.BuildStepContext(actor, context.TrackProfile.Minisectors[1], minisectorIndex: 1);
        var firstResult = ExecuteOwnedMinisector(actor, context.TrackProfile.Minisectors[1], 1, firstStep);
        owner.ApplyResult(firstResult);

        var secondStep = owner.BuildStepContext(firstResult.UpdatedEntrant, context.TrackProfile.Minisectors[2], minisectorIndex: 2);

        Assert.Equal(DriverEventTriggerType.IssueManagement, firstStep.RequestedTriggerType);
        Assert.True(secondStep.ContinuityContext.IssueManagementPressureCarryover > 0d);
        Assert.Equal(DriverEventTriggerType.IssueManagement, secondStep.RequestedTriggerType);
        Assert.Equal(secondStep.ContinuityContext, secondStep.EventContext?.ContinuityContext);
    }

    [Fact]
    public void Owner_BecomesAuthoritativeContinuitySourceForRacecraftConsumption()
    {
        var actor = DriverSimulationTestData.CreateEntrant(driverPageId: 44, driverName: "Actor");
        var context = DriverSimulationTestData.CreateContext(
            [
                actor,
                DriverSimulationTestData.CreateEntrant(driverPageId: 45, driverName: "Rival A"),
                DriverSimulationTestData.CreateEntrant(driverPageId: 46, driverName: "Rival B")
            ],
            weekendWeatherTruth: null);
        var fieldSnapshot = Step8SessionProjectionModel.BuildFieldSnapshot(context.Entrants, SessionType.FeatureRace);
        var owner = new Step8SessionRaceStateOwner(context, SessionType.FeatureRace, actor, fieldSnapshot);

        var firstStep = owner.BuildStepContext(actor, context.TrackProfile.Minisectors[2], minisectorIndex: 2);
        var firstResult = ExecuteOwnedMinisector(actor, context.TrackProfile.Minisectors[2], 2, firstStep);
        owner.ApplyResult(firstResult);

        var secondStep = owner.BuildStepContext(firstResult.UpdatedEntrant, context.TrackProfile.Minisectors[1], minisectorIndex: 1);
        var secondResult = ExecuteOwnedMinisector(firstResult.UpdatedEntrant, context.TrackProfile.Minisectors[1], 1, secondStep);
        var diagnostics = owner.BuildDiagnostics();

        Assert.Equal(secondStep.RequestedTriggerType, secondResult.RacecraftEvaluation.TriggerType);
        Assert.Equal(secondStep.ContinuityContext, secondResult.RacecraftEvaluation.EventContext?.ContinuityContext);
        Assert.Equal(secondStep.ContinuityContext, secondResult.RacecraftContinuityContext);
        Assert.True(diagnostics.Windows.Count >= 2);
        Assert.Contains(diagnostics.Windows, trace => trace.NearbyEntrantKeys.Count >= 1);
    }

    private DriverMinisectorExecutionResult ExecuteOwnedMinisector(
        SimulationEntrant entrant,
        MinisectorDefinition minisector,
        int minisectorIndex,
        Step8SessionRaceStateOwner.Step8SessionStepContext stepContext)
    {
        var request = new DriverMinisectorExecutionRequest(
            entrant,
            DriverSimulationTestData.CreateSeriesProfile(),
            minisector,
            stepContext.LapContext,
            minisectorIndex,
            BaseSeed: 12345,
            MinisectorLengthMeters: 250d,
            NominalDeltaTimeSeconds: 4.5d,
            RequestedTriggerType: stepContext.RequestedTriggerType,
            EventContext: stepContext.EventContext,
            MentalCadenceContext: new MentalCadenceContext(
                MentalCadenceBoundary.MinisectorSample,
                SessionSequence: 1,
                LapNumber: stepContext.LapContext.LapNumber,
                MinisectorIndex: minisectorIndex,
                IsFinalMinisectorOfLap: false,
                IsSessionBoundary: false,
                IsWeekendBoundary: false));

        return _pipeline.ExecuteMinisector(request);
    }

    private static SimulationEntrant CreateSlowEntrant(long driverPageId, string driverName)
    {
        var entrant = DriverSimulationTestData.CreateEntrant(
            driverPageId: driverPageId,
            driverName: driverName,
            teamId: 20,
            teamName: "Traffic Team");
        var slowerSnapshot = DriverSimulationTestData.CreateSnapshot(
            teamId: 20,
            setupWindow: 52,
            tireManagement: 51,
            reliability: 62,
            powerOutput: 48,
            dragEfficiency: 49,
            entryStability: 50,
            mediumSpeedCornering: 49,
            highSpeedCornering: 48);

        return entrant with { CarSnapshot = slowerSnapshot };
    }

    private static SimulationEntrant CreateIssueEntrant()
    {
        var entrant = DriverSimulationTestData.CreateEntrant(driverPageId: 55, driverName: "Issue Driver");
        return entrant.WithDriverFoundation(
            entrant.DriverFoundation with
            {
                ExternalContextRefs = entrant.DriverFoundation.ExternalContextRefs with
                {
                    VehiclePerformanceState = entrant.DriverFoundation.ExternalContextRefs.VehiclePerformanceState with
                    {
                        HasActiveIssue = true,
                        IssueSeverity = 0.72d,
                        ReliabilityBuffer = 0.82d,
                        DeratingResistance = 0.80d,
                        FailureResistance = 0.79d
                    }
                }
            });
    }
}
