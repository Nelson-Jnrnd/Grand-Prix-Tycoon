using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.RaceWeekend.Weather;

public sealed record SessionWeatherTruth(
    SurfaceStateClass SurfaceStateClass,
    double SurfaceWetnessFraction,
    double StandingWaterFraction,
    double VisibilityFraction);

public sealed record WeekendWeatherTruth(
    int WeekendSeed,
    IReadOnlyDictionary<SessionType, SessionWeatherTruth> SessionTruthByType);
