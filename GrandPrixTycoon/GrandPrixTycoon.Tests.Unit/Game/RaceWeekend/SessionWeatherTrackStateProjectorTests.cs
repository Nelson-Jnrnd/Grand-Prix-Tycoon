using GrandPrixTycoon.Application.Game.RaceWeekend.Weather;
using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Tests.Unit.Game.RaceWeekend;

public sealed class SessionWeatherTrackStateProjectorTests
{
    private readonly SessionWeatherTrackStateProjector _projector = new();

    [Fact]
    public void Project_MapsSessionTruthAndPreservesBaselineFields()
    {
        var baseline = new WeatherTrackState(
            AmbientTempC: 21d,
            TrackTempC: 30d,
            TrackRubberFraction: 0.62d,
            SurfaceWetnessFraction: 0d,
            StandingWaterFraction: 0d,
            VisibilityFraction: 1d,
            SurfaceStateClass: SurfaceStateClass.Dry);
        var weekendTruth = new WeekendWeatherTruth(
            12345,
            new Dictionary<SessionType, SessionWeatherTruth>
            {
                [SessionType.FeatureRace] = new(
                    SurfaceStateClass.Wet,
                    SurfaceWetnessFraction: 0.68d,
                    StandingWaterFraction: 0.14d,
                    VisibilityFraction: 0.74d)
            });

        var projected = _projector.Project(baseline, weekendTruth, SessionType.FeatureRace);

        Assert.Equal(21d, projected.AmbientTempC);
        Assert.Equal(30d, projected.TrackTempC);
        Assert.Equal(0.62d, projected.TrackRubberFraction);
        Assert.Equal(SurfaceStateClass.Wet, projected.SurfaceStateClass);
        Assert.Equal(0.68d, projected.SurfaceWetnessFraction);
        Assert.Equal(0.14d, projected.StandingWaterFraction);
        Assert.Equal(0.74d, projected.VisibilityFraction);
    }

    [Fact]
    public void Project_MissingTruthFallsBackToBaseline()
    {
        var baseline = DriverModel.DriverSimulationTestData.CreateFoundation().ExternalContextRefs.WeatherTrackState;

        var projected = _projector.Project(baseline, weekendWeatherTruth: null, SessionType.Qualifying);

        Assert.Equal(baseline, projected);
    }
}
