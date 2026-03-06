using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Game;

/// <summary>
/// The result of advancing time to the next event.
/// </summary>
public sealed record AdvanceResult(
    SeasonEvent Event,
    DateOnly PreviousDate,
    DateOnly NewDate);
