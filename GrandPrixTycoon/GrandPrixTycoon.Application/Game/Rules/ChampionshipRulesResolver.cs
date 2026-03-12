using GrandPrixTycoon.Domain.ChampionshipRules;

namespace GrandPrixTycoon.Application.Game.Rules;

/// <summary>
/// Resolves effective rules for a specific round by:
/// 1. Mapping the DB series ID to a slug
/// 2. Finding the matching season-era rules profile
/// 3. Checking for round-level overrides
/// 4. Building the resolved rules with concrete weekend format and scoring profiles
/// </summary>
public sealed class ChampionshipRulesResolver : IChampionshipRulesResolver
{
    private readonly ISeriesSlugResolver _slugResolver;
    private readonly IChampionshipRulesValidator _validator;

    public ChampionshipRulesResolver(
        ISeriesSlugResolver slugResolver,
        IChampionshipRulesValidator validator)
    {
        _slugResolver = slugResolver ?? throw new ArgumentNullException(nameof(slugResolver));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _validator.ValidateConfiguredProfiles();
    }

    public async Task<ResolvedRoundRules?> ResolveAsync(
        int seriesId, int seasonYear, int round,
        CancellationToken ct = default)
    {
        var slug = await _slugResolver.ResolveSlugAsync(seriesId, ct).ConfigureAwait(false);
        if (slug is null) return null;

        // Find the matching season-era profile
        var profile = SeasonRulesProfiles.All
            .FirstOrDefault(p =>
                p.SeriesSlug.Equals(slug, StringComparison.OrdinalIgnoreCase) &&
                seasonYear >= p.FromYear &&
                seasonYear <= p.ToYear);

        if (profile is null) return null;

        // Check for round-level format override (e.g. F1 sprint rounds)
        var roundOverride = RoundOverrides.All
            .FirstOrDefault(o =>
                o.SeriesSlug.Equals(slug, StringComparison.OrdinalIgnoreCase) &&
                o.Year == seasonYear &&
                o.Round == round);

        var formatKey = roundOverride?.WeekendFormatKey ?? profile.DefaultWeekendFormatKey;

        if (!WeekendFormats.All.TryGetValue(formatKey, out var format))
            return null;

        // Build scoring map: for each scored session in the format,
        // resolve its scoring profile from the session definition or era defaults
        var scoringMap = new Dictionary<SessionType, ScoringProfile>();

        foreach (var session in format.Sessions)
        {
            if (!session.AwardsPoints || session.ScoringProfileKey is null)
                continue;

            if (ScoringProfiles.All.TryGetValue(session.ScoringProfileKey, out var scoringProfile))
            {
                scoringMap[session.Type] = scoringProfile;
            }
        }

        var championshipSessions = format.Sessions
            .Where(session => session.AwardsPoints)
            .Select(session => session.Type)
            .Union(profile.ChampionshipSessions)
            .ToHashSet();

        return new ResolvedRoundRules(
            profile.ProfileKey,
            profile.SeriesSlug,
            seasonYear,
            round,
            format.Key,
            format,
            scoringMap,
            championshipSessions,
            profile.TeamPointsPolicy,
            profile.SupportsAmendments);
    }
}
