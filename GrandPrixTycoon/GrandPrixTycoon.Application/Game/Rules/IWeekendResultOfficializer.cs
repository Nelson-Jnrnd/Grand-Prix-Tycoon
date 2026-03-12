using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Domain.ChampionshipRules;

namespace GrandPrixTycoon.Application.Game.Rules;

public interface IWeekendResultOfficializer
{
    OfficialWeekendResult Officialize(
        RawWeekendOutcome rawWeekend,
        ResolvedRoundRules rules,
        int seasonId,
        string source);
}
