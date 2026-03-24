namespace GrandPrixTycoon.Application.Game.RaceWeekend;

public sealed class AdvancedRaceWeekendResolver : IRaceWeekendResolver
{
    private readonly RaceWeekendSimulationBridge _bridge;
    private readonly Step8BridgeArtifactStore _artifactStore;

    public AdvancedRaceWeekendResolver(
        RaceWeekendSimulationBridge bridge,
        Step8BridgeArtifactStore artifactStore)
    {
        _bridge = bridge ?? throw new ArgumentNullException(nameof(bridge));
        _artifactStore = artifactStore ?? throw new ArgumentNullException(nameof(artifactStore));
    }

    public RawWeekendOutcome Resolve(RaceWeekendSimulationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var artifact = _bridge.BuildInternal(context);
        _artifactStore.Store(context.GameId, context.Weekend.Round, artifact);
        var bridge = artifact.PublicResult;

        var qualifying = BuildQualifying(context, bridge);
        var gridByDriver = qualifying
            .Select((entry, index) => new { entry.DriverPageId, GridPosition = index + 1 })
            .ToDictionary(x => DriverKey(x.DriverPageId), x => x.GridPosition);
        var classification = BuildRace(context, bridge, gridByDriver);

        return new RawWeekendOutcome(
            context.Weekend.Round,
            context.Weekend.RaceId,
            context.Weekend.RaceName,
            nameof(AdvancedRaceWeekendResolver),
            [
                new RawSessionResult(
                    Domain.ChampionshipRules.SessionType.Qualifying,
                    "Qualifying",
                    WeekendSessionResultKind.Grid,
                    qualifying,
                    []),
                new RawSessionResult(
                    Domain.ChampionshipRules.SessionType.FeatureRace,
                    "Race",
                    WeekendSessionResultKind.Classification,
                    [],
                    classification)
            ]);
    }

    private static IReadOnlyList<RawQualifyingEntry> BuildQualifying(
        RaceWeekendSimulationContext context,
        SimulationBridgeResult bridge)
    {
        return bridge.Entrants
            .Select(profile => new
            {
                profile.Entrant,
                Score = profile.SessionPace.QualifyingPace +
                        StableRandom.Range(-2.5, 2.5,
                            context.BaseSeed, "qualifying", profile.Entrant.DriverPageId, profile.Entrant.TeamId)
            })
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Entrant.TeamName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Entrant.DriverName, StringComparer.OrdinalIgnoreCase)
            .Select((x, index) => new RawQualifyingEntry(
                x.Entrant.EntryId,
                x.Entrant.DriverPageId,
                x.Entrant.DriverName,
                x.Entrant.TeamId,
                x.Entrant.TeamName,
                GridPosition: index + 1))
            .ToList();
    }

    private static IReadOnlyList<RawClassificationEntry> BuildRace(
        RaceWeekendSimulationContext context,
        SimulationBridgeResult bridge,
        IReadOnlyDictionary<string, int> gridByDriver)
    {
        var finishers = new List<(EntrantEventPerformanceProfile Profile, double Score)>();
        var dnfs = new List<(EntrantEventPerformanceProfile Profile, double Score)>();

        foreach (var profile in bridge.Entrants)
        {
            var grid = gridByDriver.TryGetValue(DriverKey(profile.Entrant.DriverPageId), out var gridPosition)
                ? gridPosition
                : bridge.Entrants.Count;

            var raceVariance = StableRandom.Range(
                -3.5, 3.5,
                context.BaseSeed, "race-variance", profile.Entrant.DriverPageId, profile.Entrant.TeamId);

            var gridInfluence = Math.Max(0, 8 - grid) * 0.35;
            var derating = StableRandom.Value01(
                context.BaseSeed, "derating-check", profile.Entrant.DriverPageId, profile.Entrant.TeamId)
                < Math.Clamp(profile.SessionPace.DeratingExposure * 1.25, 0.02, 0.22)
                    ? StableRandom.Range(1.5, 4.0,
                        context.BaseSeed, "derating-amount", profile.Entrant.DriverPageId, profile.Entrant.TeamId)
                    : 0.0;

            var score = profile.SessionPace.RacePace + raceVariance + gridInfluence - derating;
            var retires = StableRandom.Value01(
                    context.BaseSeed, "retirement-check", profile.Entrant.DriverPageId, profile.Entrant.TeamId)
                < profile.SessionPace.FailureExposure;

            if (retires)
            {
                var dnfScore = score + StableRandom.Range(
                    -2.0, 1.0,
                    context.BaseSeed, "dnf-order", profile.Entrant.DriverPageId, profile.Entrant.TeamId);
                dnfs.Add((profile, dnfScore));
                continue;
            }

            finishers.Add((profile, score));
        }

        var orderedFinishers = finishers
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Profile.Entrant.TeamName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Profile.Entrant.DriverName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var orderedDnfs = dnfs
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Profile.Entrant.TeamName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Profile.Entrant.DriverName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var results = new List<RawClassificationEntry>(bridge.Entrants.Count);
        var position = 1;

        foreach (var finisher in orderedFinishers)
        {
            results.Add(new RawClassificationEntry(
                finisher.Profile.Entrant.EntryId,
                finisher.Profile.Entrant.DriverPageId,
                finisher.Profile.Entrant.DriverName,
                finisher.Profile.Entrant.TeamId,
                finisher.Profile.Entrant.TeamName,
                FinishPosition: position++,
                Status: RawClassificationStatus.Classified,
                StatusReason: null));
        }

        foreach (var dnf in orderedDnfs)
        {
            results.Add(new RawClassificationEntry(
                dnf.Profile.Entrant.EntryId,
                dnf.Profile.Entrant.DriverPageId,
                dnf.Profile.Entrant.DriverName,
                dnf.Profile.Entrant.TeamId,
                dnf.Profile.Entrant.TeamName,
                FinishPosition: position++,
                Status: RawClassificationStatus.NotClassified,
                StatusReason: "Retired"));
        }

        return results;
    }

    private static string DriverKey(long? driverPageId) =>
        driverPageId?.ToString() ?? "unknown";
}
