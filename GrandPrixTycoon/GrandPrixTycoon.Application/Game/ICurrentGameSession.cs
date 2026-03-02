using GrandPrixTycoon.Domain.Game;

namespace GrandPrixTycoon.Application.Game;

/// <summary>
/// Ambient singleton service that tracks the currently active game session.
/// Set when navigating into a game; read by the in-game layout and sub-pages.
/// </summary>
public interface ICurrentGameSession
{
    Guid GameId { get; }
    string TeamName { get; }
    string SeriesName { get; }
    bool IsSet { get; }

    event Action? OnSessionChanged;

    void Set(GameSession session);
    void Clear();
}
