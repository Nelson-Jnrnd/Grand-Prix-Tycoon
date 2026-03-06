using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Championship;

/// <summary>
/// A point-in-time view of the active championship season state.
/// </summary>
public sealed record ChampionshipSnapshot(
    int SeasonId,
    int CompletedRounds,
    int TotalRounds,
    IReadOnlyList<int> CompletedRoundNumbers,
    IReadOnlyList<DriverStandingRow> DriverStandings,
    IReadOnlyList<TeamStandingRow> TeamStandings);
