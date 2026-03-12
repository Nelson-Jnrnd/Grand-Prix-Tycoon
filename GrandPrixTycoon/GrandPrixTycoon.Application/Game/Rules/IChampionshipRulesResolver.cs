using GrandPrixTycoon.Domain.ChampionshipRules;

namespace GrandPrixTycoon.Application.Game.Rules;

/// <summary>
/// Given a series ID, season year, and round number, resolves the effective
/// championship rules (weekend format and scoring profiles).
/// Throws if configured rules are invalid. Returns null if no rules are defined for the given series.
/// </summary>
public interface IChampionshipRulesResolver
{
    Task<ResolvedRoundRules?> ResolveAsync(
        int seriesId, int seasonYear, int round,
        CancellationToken ct = default);
}
