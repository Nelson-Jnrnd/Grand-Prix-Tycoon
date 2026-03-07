using GrandPrixTycoon.Domain.RaceWeekend;
using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Game.RaceWeekend;

/// <summary>
/// Produces qualifying and race results for a race weekend.
/// Implementations can range from random placeholders to data-driven simulations.
/// </summary>
public interface IRaceWeekendResolver
{
    RaceWeekendResult Resolve(
        int round,
        int raceId,
        string raceName,
        IReadOnlyList<EntryWithDrivers> entries);
}
