using GrandPrixTycoon.Application.Championship;
using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.RaceWeekend;

namespace GrandPrixTycoon.Application.Game.Rules;

public sealed class WeekendResultOfficializer : IWeekendResultOfficializer
{
    private readonly IResultScorer _scorer;

    public WeekendResultOfficializer(IResultScorer scorer)
    {
        _scorer = scorer ?? throw new ArgumentNullException(nameof(scorer));
    }

    public OfficialWeekendResult Officialize(
        RawWeekendOutcome rawWeekend,
        ResolvedRoundRules rules,
        int seasonId,
        string source)
    {
        ArgumentNullException.ThrowIfNull(rawWeekend);
        ArgumentNullException.ThrowIfNull(rules);

        var officialSessions = rawWeekend.Sessions
            .Select(session => session.Kind switch
            {
                WeekendSessionResultKind.Grid => new OfficialSessionResult(
                    session.SessionType,
                    session.SessionName,
                    session.Kind,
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
            })
            .ToList();

        var championshipSession = officialSessions
            .FirstOrDefault(s => s.SessionType == SessionType.FeatureRace && s.Kind == WeekendSessionResultKind.Classification)
            ?? throw new InvalidOperationException("Feature race classification is required to build the official round result.");

        var driverEntries = championshipSession.Classification.Select(entry => new OfficialDriverResultEntry(
            entry.DriverPageId,
            entry.DriverName,
            entry.TeamId,
            entry.TeamName,
            entry.FinishPosition,
            entry.PointsAwarded,
            entry.IsClassified)).ToList();

        var teamEntries = driverEntries
            .GroupBy(r => (r.TeamId, r.TeamName))
            .Select(group => new OfficialTeamResultEntry(
                group.Key.TeamId,
                group.Key.TeamName,
                ChampionshipPosition: 0,
                PointsAwarded: group.Sum(x => x.PointsAwarded)))
            .OrderByDescending(entry => entry.PointsAwarded)
            .ThenBy(entry => entry.TeamName, StringComparer.OrdinalIgnoreCase)
            .Select((entry, index) => entry with { ChampionshipPosition = index + 1 })
            .ToList();

        return new OfficialWeekendResult(
            rawWeekend.Round,
            rawWeekend.RaceId,
            rawWeekend.RaceName,
            officialSessions,
            new OfficialRoundResult(
                seasonId,
                rawWeekend.Round,
                rawWeekend.RaceId,
                rawWeekend.RaceName,
                OfficialRoundResultStatus.Official,
                1,
                source,
                driverEntries,
                teamEntries));
    }
}
