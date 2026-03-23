using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.RaceWeekend.Weather;

public sealed class SessionWeatherTrackStateProjector
{
    public WeatherTrackState Project(
        WeatherTrackState baseline,
        WeekendWeatherTruth? weekendWeatherTruth,
        SessionType sessionType)
    {
        ArgumentNullException.ThrowIfNull(baseline);

        if (weekendWeatherTruth is null ||
            !weekendWeatherTruth.SessionTruthByType.TryGetValue(sessionType, out var sessionTruth))
        {
            return baseline;
        }

        return baseline with
        {
            SurfaceStateClass = sessionTruth.SurfaceStateClass,
            SurfaceWetnessFraction = sessionTruth.SurfaceWetnessFraction,
            StandingWaterFraction = sessionTruth.StandingWaterFraction,
            VisibilityFraction = sessionTruth.VisibilityFraction
        };
    }
}
