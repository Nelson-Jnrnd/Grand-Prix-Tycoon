using GrandPrixTycoon.Domain.Game;

namespace GrandPrixTycoon.Infrastructure.Game.Json;

internal sealed class GameSessionRecord
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int SeriesId { get; set; }
    public string SeriesName { get; set; } = string.Empty;
    public int TeamId { get; set; }
    public string TeamName { get; set; } = string.Empty;
    public DateOnly CurrentDate { get; set; }
    public int CurrentSeasonId { get; set; }
    public GameStatus Status { get; set; }
    public SeasonPhase Phase { get; set; }
    public int CurrentRound { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset LastPlayedAt { get; set; }
}
