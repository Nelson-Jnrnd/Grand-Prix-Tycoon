using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Domain.ChampionshipRules;

namespace GrandPrixTycoon.Application.Game.Rules;

public interface IChampionshipRulesValidator
{
    void ValidateConfiguredProfiles();

    void ValidateRawOutcome(RawWeekendOutcome rawWeekend, ResolvedRoundRules rules);
}
