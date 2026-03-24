using GrandPrixTycoon.Application.Game.RaceWeekend;

namespace GrandPrixTycoon.Application.Game.Drivers;

public sealed class DriverInsightRuntimeStore
{
    private readonly object _sync = new();
    private readonly Dictionary<Guid, Dictionary<long, WeekendDriverDebriefEntry>> _entriesByGame = [];

    public bool TryGet(Guid gameId, long driverPageId, out WeekendDriverDebriefEntry? entry)
    {
        lock (_sync)
        {
            if (_entriesByGame.TryGetValue(gameId, out var gameEntries) &&
                gameEntries.TryGetValue(driverPageId, out var resolved))
            {
                entry = resolved;
                return true;
            }
        }

        entry = null;
        return false;
    }

    public void Upsert(Guid gameId, WeekendDriverDebriefEntry entry)
    {
        if (!entry.DriverPageId.HasValue)
        {
            return;
        }

        lock (_sync)
        {
            if (!_entriesByGame.TryGetValue(gameId, out var gameEntries))
            {
                gameEntries = [];
                _entriesByGame[gameId] = gameEntries;
            }

            gameEntries[entry.DriverPageId.Value] = entry;
        }
    }

    public IReadOnlyList<WeekendDriverDebriefEntry> GetByTeam(Guid gameId, int teamId)
    {
        lock (_sync)
        {
            if (!_entriesByGame.TryGetValue(gameId, out var gameEntries))
            {
                return [];
            }

            return gameEntries.Values
                .Where(entry => entry.TeamId == teamId)
                .OrderByDescending(entry => entry.ObservabilityState.ReportState.LatestInsights.Any(insight => insight.IsNew))
                .ThenByDescending(entry => entry.ObservabilityState.BeliefState.OverallKnowledgeRating)
                .ThenBy(entry => entry.DriverName, StringComparer.Ordinal)
                .ToList();
        }
    }
}
