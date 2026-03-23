namespace GrandPrixTycoon.Application.Game.RaceWeekend.Weather;

public interface IWeekendWeatherTruthResolver
{
    WeekendWeatherTruth Resolve(
        Guid gameId,
        RaceWeekendContext weekend,
        string seriesSlug);
}
