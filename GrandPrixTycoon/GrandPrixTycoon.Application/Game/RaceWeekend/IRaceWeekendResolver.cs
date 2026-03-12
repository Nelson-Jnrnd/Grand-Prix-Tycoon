namespace GrandPrixTycoon.Application.Game.RaceWeekend;

/// <summary>
/// Produces qualifying and race results for a race weekend.
/// Implementations can range from random placeholders to data-driven simulations.
/// </summary>
public interface IRaceWeekendResolver
{
    RawWeekendOutcome Resolve(RaceWeekendSimulationContext context);
}
