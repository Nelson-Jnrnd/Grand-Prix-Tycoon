namespace GrandPrixTycoon.Application.Game;

/// <summary>
/// Request object for creating a new game session.
/// </summary>
public sealed record CreateGameRequest(
    string GameName,
    int SeriesId,
    int TeamId);
