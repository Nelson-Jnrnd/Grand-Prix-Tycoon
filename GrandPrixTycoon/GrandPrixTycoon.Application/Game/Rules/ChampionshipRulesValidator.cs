using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Domain.ChampionshipRules;

namespace GrandPrixTycoon.Application.Game.Rules;

public sealed class ChampionshipRulesValidator : IChampionshipRulesValidator
{
    private int _validated;

    public void ValidateConfiguredProfiles()
    {
        if (Interlocked.Exchange(ref _validated, 1) == 1)
            return;

        foreach (var profile in SeasonRulesProfiles.All)
        {
            if (!WeekendFormats.All.TryGetValue(profile.DefaultWeekendFormatKey, out var format))
            {
                throw new InvalidOperationException(
                    $"Rules profile '{profile.ProfileKey}' references unknown weekend format '{profile.DefaultWeekendFormatKey}'.");
            }

            foreach (var sessionType in profile.ChampionshipSessions)
            {
                var session = format.Sessions.FirstOrDefault(s => s.Type == sessionType);
                if (session is null)
                {
                    throw new InvalidOperationException(
                        $"Rules profile '{profile.ProfileKey}' requires championship session '{sessionType}' that does not exist in format '{format.Key}'.");
                }

                if (!session.AwardsPoints || string.IsNullOrWhiteSpace(session.ScoringProfileKey))
                {
                    throw new InvalidOperationException(
                        $"Rules profile '{profile.ProfileKey}' requires championship session '{sessionType}' to award points in format '{format.Key}'.");
                }

                if (!ScoringProfiles.All.ContainsKey(session.ScoringProfileKey))
                {
                    throw new InvalidOperationException(
                        $"Rules profile '{profile.ProfileKey}' references unknown scoring profile '{session.ScoringProfileKey}' for session '{sessionType}'.");
                }
            }
        }

        foreach (var format in WeekendFormats.All.Values)
        {
            foreach (var session in format.Sessions.Where(s => s.AwardsPoints))
            {
                if (string.IsNullOrWhiteSpace(session.ScoringProfileKey))
                {
                    throw new InvalidOperationException(
                        $"Weekend format '{format.Key}' contains a point-scoring session '{session.Type}' without a scoring profile key.");
                }

                if (!ScoringProfiles.All.ContainsKey(session.ScoringProfileKey))
                {
                    throw new InvalidOperationException(
                        $"Weekend format '{format.Key}' references unknown scoring profile '{session.ScoringProfileKey}'.");
                }
            }
        }

        foreach (var roundOverride in RoundOverrides.All)
        {
            if (!WeekendFormats.All.ContainsKey(roundOverride.WeekendFormatKey))
            {
                throw new InvalidOperationException(
                    $"Round override for series '{roundOverride.SeriesSlug}' year {roundOverride.Year} round {roundOverride.Round} references unknown format '{roundOverride.WeekendFormatKey}'.");
            }
        }
    }

    public void ValidateRawOutcome(RawWeekendOutcome rawWeekend, ResolvedRoundRules rules)
    {
        ArgumentNullException.ThrowIfNull(rawWeekend);
        ArgumentNullException.ThrowIfNull(rules);

        var allowedSessionTypes = rules.WeekendFormat.Sessions
            .Select(s => s.Type)
            .ToHashSet();

        var rawSessionTypes = new HashSet<SessionType>();
        foreach (var session in rawWeekend.Sessions)
        {
            if (!allowedSessionTypes.Contains(session.SessionType))
            {
                throw new InvalidOperationException(
                    $"Raw weekend contains unsupported session '{session.SessionType}' for rules format '{rules.WeekendFormatKey}'.");
            }

            if (!rawSessionTypes.Add(session.SessionType))
            {
                throw new InvalidOperationException(
                    $"Raw weekend contains duplicate session '{session.SessionType}'.");
            }

            var expectedKind = session.Kind == WeekendSessionResultKind.Grid
                ? session.Grid.Count > 0 && session.Classification.Count == 0
                : session.Grid.Count == 0 && session.Classification.Count > 0;

            if (!expectedKind)
            {
                throw new InvalidOperationException(
                    $"Raw weekend session '{session.SessionType}' has inconsistent payload for kind '{session.Kind}'.");
            }
        }

        foreach (var requiredSession in rules.ChampionshipSessions)
        {
            var session = rawWeekend.Sessions.FirstOrDefault(s => s.SessionType == requiredSession);
            if (session is null)
            {
                throw new InvalidOperationException(
                    $"Raw weekend is missing required championship session '{requiredSession}' for format '{rules.WeekendFormatKey}'.");
            }

            if (session.Kind != WeekendSessionResultKind.Classification)
            {
                throw new InvalidOperationException(
                    $"Championship session '{requiredSession}' must provide a classification result.");
            }
        }
    }
}
