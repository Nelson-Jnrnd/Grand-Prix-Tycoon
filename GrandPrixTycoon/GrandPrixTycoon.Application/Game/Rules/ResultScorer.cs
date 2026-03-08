using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.RaceWeekend;

namespace GrandPrixTycoon.Application.Game.Rules;

/// <summary>
/// Applies the appropriate scoring profile to raw classification results.
/// </summary>
public sealed class ResultScorer : IResultScorer
{
    public RaceClassification Score(
        RaceClassification rawClassification,
        SessionType sessionType,
        ResolvedRoundRules rules)
    {
        if (!rules.ScoringBySession.TryGetValue(sessionType, out var profile))
        {
            // No scoring profile for this session type — return as-is
            return rawClassification;
        }

        var scored = rawClassification.Results.Select(entry =>
        {
            var points = entry.IsClassified
                ? profile.ForPosition(entry.FinishPosition)
                : 0m;
            return entry with { PointsAwarded = points };
        }).ToList();

        return new RaceClassification(scored);
    }
}
