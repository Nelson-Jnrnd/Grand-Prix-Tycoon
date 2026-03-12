using GrandPrixTycoon.Application.Championship;
using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.RaceWeekend;

namespace GrandPrixTycoon.Application.Game.Rules;

public sealed class WeekendResultOfficializer : IWeekendResultOfficializer
{
    private readonly IResultScorer _scorer;
    private readonly IChampionshipRulesValidator _validator;

    public WeekendResultOfficializer(
        IResultScorer scorer,
        IChampionshipRulesValidator validator)
    {
        _scorer = scorer ?? throw new ArgumentNullException(nameof(scorer));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
    }

    public OfficialWeekendResult Officialize(
        RawWeekendOutcome rawWeekend,
        ResolvedRoundRules rules,
        int seasonId,
        string source)
    {
        ArgumentNullException.ThrowIfNull(rawWeekend);
        ArgumentNullException.ThrowIfNull(rules);

        _validator.ValidateRawOutcome(rawWeekend, rules);

        var officialSessions = rawWeekend.Sessions
            .Select(session =>
            {
                rules.ScoringBySession.TryGetValue(session.SessionType, out var scoringProfile);
                return session.Kind switch
                {
                    WeekendSessionResultKind.Grid => new OfficialSessionResult(
                        session.SessionType,
                        session.SessionName,
                        session.Kind,
                        AwardsChampionshipPoints: false,
                        ScoringProfileKey: null,
                        session.Grid.Select(entry => new QualifyingEntry(
                            entry.DriverPageId,
                            entry.DriverName,
                            entry.TeamId,
                            entry.TeamName,
                            entry.GridPosition)).ToList(),
                        []),
                    WeekendSessionResultKind.Classification => new OfficialSessionResult(
                        session.SessionType,
                        session.SessionName,
                        session.Kind,
                        AwardsChampionshipPoints: rules.ChampionshipSessions.Contains(session.SessionType),
                        ScoringProfileKey: scoringProfile?.Key,
                        [],
                        _scorer.Score(
                                new RaceClassification(session.Classification.Select(entry =>
                                    new RaceClassificationEntry(
                                        entry.DriverPageId,
                                        entry.DriverName,
                                        entry.TeamId,
                                        entry.TeamName,
                                        entry.FinishPosition,
                                        0m,
                                        entry.IsClassified)).ToList()),
                                session.SessionType,
                                rules)
                            .Results),
                    _ => throw new InvalidOperationException($"Unsupported session kind '{session.Kind}'.")
                };
            })
            .ToList();

        var championshipSessions = officialSessions
            .Where(s => s.Kind == WeekendSessionResultKind.Classification && rules.ChampionshipSessions.Contains(s.SessionType))
            .ToList();

        var primarySession = championshipSessions
            .FirstOrDefault(s => s.SessionType == SessionType.FeatureRace)
            ?? championshipSessions.FirstOrDefault()
            ?? throw new InvalidOperationException("At least one scored championship classification is required to build the official round result.");

        var sessionChampionshipResults = championshipSessions
            .Select(session =>
            {
                var scoringProfileKey = session.ScoringProfileKey
                    ?? throw new InvalidOperationException($"Championship session '{session.SessionType}' is missing its scoring profile key.");

                var driverResults = session.Classification
                    .Select(entry => new OfficialDriverResultEntry(
                        entry.DriverPageId,
                        entry.DriverName,
                        entry.TeamId,
                        entry.TeamName,
                        entry.FinishPosition,
                        entry.PointsAwarded,
                        entry.IsClassified))
                    .ToList();

                var teamResults = BuildTeamResults(driverResults, rules.TeamPointsPolicy);
                return new OfficialSessionChampionshipResult(
                    session.SessionType,
                    session.SessionName,
                    scoringProfileKey,
                    driverResults,
                    teamResults);
            })
            .ToList();

        var pointsByDriver = sessionChampionshipResults
            .SelectMany(session => session.DriverResults)
            .GroupBy(result => (result.DriverPageId, result.DriverName, result.TeamId, result.TeamName))
            .ToDictionary(group => group.Key, group => group.Sum(item => item.PointsAwarded));

        var driverEntries = primarySession.Classification
            .Select(entry =>
            {
                var key = (entry.DriverPageId, entry.DriverName, entry.TeamId, entry.TeamName);
                return new OfficialDriverResultEntry(
                    entry.DriverPageId,
                    entry.DriverName,
                    entry.TeamId,
                    entry.TeamName,
                    entry.FinishPosition,
                    pointsByDriver.GetValueOrDefault(key),
                    entry.IsClassified);
            })
            .ToList();

        var teamEntries = BuildTeamResults(driverEntries, rules.TeamPointsPolicy);

        return new OfficialWeekendResult(
            rawWeekend.Round,
            rawWeekend.RaceId,
            rawWeekend.RaceName,
            rawWeekend.Resolver,
            rules.SeriesSlug,
            rules.ProfileKey,
            rules.WeekendFormatKey,
            officialSessions,
            new OfficialRoundResult(
                seasonId,
                rawWeekend.Round,
                rawWeekend.RaceId,
                rawWeekend.RaceName,
                rules.SeriesSlug,
                rules.ProfileKey,
                rules.WeekendFormatKey,
                rules.TeamPointsPolicy,
                OfficialRoundResultStatus.Official,
                1,
                source,
                sessionChampionshipResults,
                driverEntries,
                teamEntries));
    }

    private static IReadOnlyList<OfficialTeamResultEntry> BuildTeamResults(
        IReadOnlyList<OfficialDriverResultEntry> driverEntries,
        TeamPointsPolicy teamPointsPolicy)
    {
        return teamPointsPolicy switch
        {
            TeamPointsPolicy.SumAllDrivers => driverEntries
                .GroupBy(r => (r.TeamId, r.TeamName))
                .Select(group => new OfficialTeamResultEntry(
                    group.Key.TeamId,
                    group.Key.TeamName,
                    ChampionshipPosition: 0,
                    PointsAwarded: group.Sum(x => x.PointsAwarded)))
                .OrderByDescending(entry => entry.PointsAwarded)
                .ThenBy(entry => entry.TeamName, StringComparer.OrdinalIgnoreCase)
                .Select((entry, index) => entry with { ChampionshipPosition = index + 1 })
                .ToList(),
            _ => throw new InvalidOperationException($"Unsupported team points policy '{teamPointsPolicy}'.")
        };
    }
}
