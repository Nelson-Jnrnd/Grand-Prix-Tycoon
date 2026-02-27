namespace GrandPrixTycoon.Infrastructure.Game.Json;

internal sealed class GameSessionDocument
{
    public List<GameSessionRecord> Sessions { get; set; } = [];
}
