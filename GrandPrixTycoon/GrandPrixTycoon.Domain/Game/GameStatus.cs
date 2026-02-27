namespace GrandPrixTycoon.Domain.Game;

/// <summary>
/// Represents the status of a game session.
/// </summary>
public enum GameStatus
{
    /// <summary>
    /// Game is active and can be continued.
    /// </summary>
    Active,

    /// <summary>
    /// Game has been explicitly ended by the player.
    /// </summary>
    Completed,

    /// <summary>
    /// Game session has been archived (kept for history but not playable).
    /// </summary>
    Archived
}
