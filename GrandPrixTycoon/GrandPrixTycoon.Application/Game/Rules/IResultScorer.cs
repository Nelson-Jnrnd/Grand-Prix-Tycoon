using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.RaceWeekend;

namespace GrandPrixTycoon.Application.Game.Rules;

/// <summary>
/// Applies scoring rules to raw race classification entries.
/// Takes classification with PointsAwarded=0 (raw positions)
/// and returns entries with points assigned according to the resolved rules.
/// </summary>
public interface IResultScorer
{
    RaceClassification Score(
        RaceClassification rawClassification,
        SessionType sessionType,
        ResolvedRoundRules rules);
}
