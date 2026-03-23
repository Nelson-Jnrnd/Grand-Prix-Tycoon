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

        // Defensive emergency fallback: if truth was not resolved (null context) or the requested
        // session type has no entry in the truth map, the session runs on the factory-initialised
        // neutral dry baseline. This is NOT the intended production path — the context factory
        // always resolves a non-null WeekendWeatherTruth containing entries for all simulated sessions.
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
