using GrandPrixTycoon.Domain.Game;
using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Game;

/// <summary>
/// Snapshot of the current season progression state.
/// </summary>
public sealed record SeasonProgressInfo(
    SeasonPhase Phase,
    int CurrentRound,
    int TotalRounds,
    DateOnly CurrentDate,
    SeasonEvent? NextEvent,
    IReadOnlyList<SeasonEvent> UpcomingEvents,
    IReadOnlyList<SeasonEvent> CompletedEvents);
