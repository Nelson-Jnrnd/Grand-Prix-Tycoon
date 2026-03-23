using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.RaceWeekend.Weather;

public sealed class DeterministicWeekendWeatherTruthResolver : IWeekendWeatherTruthResolver
{
    public WeekendWeatherTruth Resolve(
        Guid gameId,
        RaceWeekendContext weekend,
        string seriesSlug)
    {
        ArgumentNullException.ThrowIfNull(weekend);

        var weekendSeed = StableRandom.Seed(
            gameId,
            weekend.Round,
            weekend.RaceId,
            weekend.TrackId,
            weekend.TrackName ?? weekend.RaceName,
            seriesSlug,
            "weekend-weather");

        var weekendBaseWetness = StableRandom.Range(0.0d, 0.92d, weekendSeed, "base-wetness");
        var weekendBaseStandingWater = StableRandom.Range(0.0d, 0.38d, weekendSeed, "base-standing-water");
        var weekendBaseVisibilityLoss = StableRandom.Range(0.0d, 0.20d, weekendSeed, "base-visibility-loss");

        var sessionTruthByType = new Dictionary<SessionType, SessionWeatherTruth>
        {
            [SessionType.Qualifying] = ResolveSessionTruth(
                weekendSeed,
                SessionType.Qualifying,
                weekendBaseWetness,
                weekendBaseStandingWater,
                weekendBaseVisibilityLoss),
            [SessionType.FeatureRace] = ResolveSessionTruth(
                weekendSeed,
                SessionType.FeatureRace,
                weekendBaseWetness,
                weekendBaseStandingWater,
                weekendBaseVisibilityLoss)
        };

        return new WeekendWeatherTruth(weekendSeed, sessionTruthByType);
    }

    private static SessionWeatherTruth ResolveSessionTruth(
        int weekendSeed,
        SessionType sessionType,
        double weekendBaseWetness,
        double weekendBaseStandingWater,
        double weekendBaseVisibilityLoss)
    {
        var wetnessBias = sessionType switch
        {
            SessionType.Qualifying => -0.03d,
            SessionType.FeatureRace => 0.05d,
            _ => 0d
        };
        var standingWaterBias = sessionType switch
        {
            SessionType.Qualifying => -0.015d,
            SessionType.FeatureRace => 0.03d,
            _ => 0d
        };
        var visibilityBias = sessionType switch
        {
            SessionType.Qualifying => 0.015d,
            SessionType.FeatureRace => 0.04d,
            _ => 0d
        };

        var wetness = Clamp01(
            weekendBaseWetness +
            StableRandom.Range(-0.08d, 0.08d, weekendSeed, sessionType, "wetness") +
            wetnessBias);

        var standingWater = wetness <= 0.10d
            ? 0d
            : Clamp01(
                (weekendBaseStandingWater * (0.35d + (wetness * 0.85d))) +
                StableRandom.Range(-0.05d, 0.05d, weekendSeed, sessionType, "standing-water") +
                standingWaterBias);

        var visibility = Clamp01(
            1.0d -
            weekendBaseVisibilityLoss -
            (wetness * 0.18d) -
            (standingWater * 0.22d) -
            StableRandom.Range(0.0d, 0.05d, weekendSeed, sessionType, "visibility-loss") -
            visibilityBias);

        return new SessionWeatherTruth(
            ResolveSurfaceStateClass(wetness, standingWater),
            wetness,
            standingWater,
            visibility);
    }

    internal static SurfaceStateClass ResolveSurfaceStateClass(
        double wetness,
        double standingWater)
    {
        if (standingWater >= 0.22d || wetness >= 0.72d)
        {
            return SurfaceStateClass.StandingWater;
        }

        if (wetness >= 0.34d)
        {
            return SurfaceStateClass.Wet;
        }

        if (wetness >= 0.08d)
        {
            return SurfaceStateClass.Damp;
        }

        return SurfaceStateClass.Dry;
    }

    private static double Clamp01(double value) => Math.Clamp(value, 0d, 1d);
}
