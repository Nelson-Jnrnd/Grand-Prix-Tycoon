using GrandPrixTycoon.Domain.Game;

namespace GrandPrixTycoon.Application.Game;

/// <summary>
/// Summary DTO for saved games list.
/// </summary>
public sealed record GameSessionSummary(
    Guid Id,
    string Name,
    string SeriesName,
    string TeamName,
    int CurrentYear,
    DateOnly CurrentDate,
    GameStatus Status,
    DateTimeOffset LastPlayedAt)
{
    public static GameSessionSummary FromDomain(GameSession session, int currentYear) =>
        new(
            session.Id,
            session.Name,
            session.SeriesName,
            session.TeamName,
            currentYear,
            session.CurrentDate,
            session.Status,
            session.LastPlayedAt);
}
