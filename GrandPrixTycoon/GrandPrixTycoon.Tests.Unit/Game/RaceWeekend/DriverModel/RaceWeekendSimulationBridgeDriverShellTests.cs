using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Application.Game.RaceWeekend.DriverModel;

namespace GrandPrixTycoon.Tests.Unit.Game.RaceWeekend.DriverModel;

public sealed class RaceWeekendSimulationBridgeDriverShellTests
{
    [Fact]
    public void Build_UsesDriverShellAndReturnsDeterministicProfiles()
    {
        var bridge = new RaceWeekendSimulationBridge(new DriverSimulationPipeline());
        var entrant = DriverSimulationTestData.CreateEntrant();
        var context = DriverSimulationTestData.CreateContext(entrant);

        var first = bridge.Build(context);
        var second = bridge.Build(context);
        var firstProfile = Assert.Single(first.Entrants);
        var secondProfile = Assert.Single(second.Entrants);

        Assert.Equal(firstProfile.SessionPace.QualifyingPace, secondProfile.SessionPace.QualifyingPace);
        Assert.Equal(firstProfile.EffectivePerformance, secondProfile.EffectivePerformance);
        Assert.True(firstProfile.Entrant.DriverFoundation.TireState.DistanceKmOnSet > entrant.DriverFoundation.TireState.DistanceKmOnSet);
        Assert.Equal(
            entrant.DriverFoundation.Driver.ProfileTruth,
            firstProfile.Entrant.DriverFoundation.Driver.ProfileTruth);
        Assert.NotNull(firstProfile.Entrant.DriverFoundation);
    }
}
