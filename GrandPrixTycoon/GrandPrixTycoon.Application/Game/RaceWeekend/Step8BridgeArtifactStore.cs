namespace GrandPrixTycoon.Application.Game.RaceWeekend;

public sealed class Step8BridgeArtifactStore
{
    private readonly Dictionary<(Guid GameId, int Round), Step8BridgeBuildArtifact> _artifacts = [];

    internal void Store(Guid gameId, int round, Step8BridgeBuildArtifact artifact)
    {
        ArgumentNullException.ThrowIfNull(artifact);
        _artifacts[(gameId, round)] = artifact;
    }

    internal bool TryGet(Guid gameId, int round, out Step8BridgeBuildArtifact? artifact)
    {
        var found = _artifacts.TryGetValue((gameId, round), out var resolved);
        artifact = resolved;
        return found;
    }

    internal void Clear(Guid gameId, int round)
    {
        _artifacts.Remove((gameId, round));
    }
}
