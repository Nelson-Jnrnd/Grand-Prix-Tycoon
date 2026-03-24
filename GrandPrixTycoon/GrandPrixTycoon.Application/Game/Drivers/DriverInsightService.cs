using GrandPrixTycoon.Application.Game.Inbox;
using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.Drivers;

public sealed class DriverInsightService : IDriverInsightService
{
    private readonly DriverInsightRuntimeStore _runtimeStore;
    private readonly IGameSessionService _sessionService;
    private readonly IInboxService _inboxService;

    public DriverInsightService(
        DriverInsightRuntimeStore runtimeStore,
        IGameSessionService sessionService,
        IInboxService inboxService)
    {
        _runtimeStore = runtimeStore ?? throw new ArgumentNullException(nameof(runtimeStore));
        _sessionService = sessionService ?? throw new ArgumentNullException(nameof(sessionService));
        _inboxService = inboxService ?? throw new ArgumentNullException(nameof(inboxService));
    }

    public async Task<WeekendDriverDebrief?> PublishWeekendInsightsAsync(
        Guid gameId,
        int teamId,
        WeekendDriverDebrief? debrief,
        CancellationToken ct = default)
    {
        if (debrief is null)
        {
            return null;
        }

        var updatedDrivers = new List<WeekendDriverDebriefEntry>(debrief.Drivers.Count);
        foreach (var driver in debrief.Drivers)
        {
            if (driver.TeamId == teamId)
            {
                updatedDrivers.Add(await ProcessDriverEntryAsync(gameId, teamId, driver, debrief.Round, ct).ConfigureAwait(false));
            }
            else
            {
                updatedDrivers.Add(driver);
            }
        }

        return debrief with
        {
            Drivers = updatedDrivers
        };
    }

    public async Task<TeamDriverInsightsVm> GetTeamInsightsAsync(Guid gameId, CancellationToken ct = default)
    {
        var session = await _sessionService.GetByIdAsync(gameId, ct).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Game session {gameId} not found.");

        var drivers = _runtimeStore.GetByTeam(gameId, session.TeamId)
            .Select(MapToVm)
            .ToList();

        return new TeamDriverInsightsVm(drivers);
    }

    private async Task<WeekendDriverDebriefEntry> ProcessDriverEntryAsync(
        Guid gameId,
        int teamId,
        WeekendDriverDebriefEntry entry,
        int round,
        CancellationToken ct)
    {
        var previousEntry = TryGetPreviousEntry(gameId, entry.DriverPageId);
        var existingRecords = previousEntry?.ObservabilityState.ReportState.DeliveryRecords.ToList() ?? [];

        var latestInsights = entry.ObservabilityState.ReportState.LatestInsights
            .Select(summary =>
            {
                var isNew = !HasDelivered(previousEntry, DriverReportDeliverySurface.TeamOverview, summary);
                return summary with { IsNew = isNew };
            })
            .OrderByDescending(summary => summary.Priority)
            .ThenBy(summary => summary.Title, StringComparer.Ordinal)
            .ToList();

        AddSurfaceRecords(
            existingRecords,
            DriverReportDeliverySurface.WeekendDebrief,
            latestInsights,
            round,
            previousEntry);
        AddSurfaceRecords(
            existingRecords,
            DriverReportDeliverySurface.TeamOverview,
            latestInsights,
            round,
            previousEntry);

        var inboxItems = latestInsights
            .Where(summary => summary.IsNew && !HasDelivered(previousEntry, DriverReportDeliverySurface.Inbox, summary))
            .OrderByDescending(summary => summary.Priority)
            .Take(2)
            .ToList();

        foreach (var summary in inboxItems)
        {
            await _inboxService.AddItemAsync(
                gameId,
                teamId,
                $"{entry.DriverName}: {summary.Title}",
                summary.Headline,
                summary.Severity == DriverInsightSeverity.Warning ? "Warning" : "Info",
                deepLinkSegment: "team",
                ct).ConfigureAwait(false);
        }

        AddSurfaceRecords(
            existingRecords,
            DriverReportDeliverySurface.Inbox,
            inboxItems,
            round,
            previousEntry);

        var reportState = entry.ObservabilityState.ReportState with
        {
            DeliveryRecords = existingRecords
                .OrderByDescending(record => record.DeliveredAtUtc)
                .Take(24)
                .ToList(),
            LatestInsights = latestInsights
        };

        var updatedEntry = entry with
        {
            ObservabilityState = entry.ObservabilityState with
            {
                ReportState = reportState
            }
        };

        _runtimeStore.Upsert(gameId, updatedEntry);
        return updatedEntry;
    }

    private WeekendDriverDebriefEntry? TryGetPreviousEntry(Guid gameId, long? driverPageId)
    {
        if (!driverPageId.HasValue)
        {
            return null;
        }

        return _runtimeStore.TryGet(gameId, driverPageId.Value, out var entry) ? entry : null;
    }

    private static bool HasDelivered(
        WeekendDriverDebriefEntry? previousEntry,
        DriverReportDeliverySurface surface,
        DriverLatestInsightSummary summary)
    {
        if (previousEntry is null)
        {
            return false;
        }

        return previousEntry.ObservabilityState.ReportState.DeliveryRecords.Any(record =>
            record.Surface == surface &&
            record.ReportType == summary.ReportType &&
            string.Equals(record.ContentHash, summary.ContentHash, StringComparison.Ordinal));
    }

    private static void AddSurfaceRecords(
        ICollection<DriverReportDeliveryRecord> records,
        DriverReportDeliverySurface surface,
        IEnumerable<DriverLatestInsightSummary> summaries,
        int round,
        WeekendDriverDebriefEntry? previousEntry)
    {
        var deliveredAtUtc = DateTimeOffset.UtcNow;
        foreach (var summary in summaries)
        {
            if (records.Any(record =>
                    record.Surface == surface &&
                    record.ReportType == summary.ReportType &&
                    string.Equals(record.ContentHash, summary.ContentHash, StringComparison.Ordinal)))
            {
                continue;
            }

            records.Add(new DriverReportDeliveryRecord(
                surface,
                summary.ReportType,
                summary.ContentHash,
                round,
                summary.Priority,
                deliveredAtUtc,
                WasNew: !HasDelivered(previousEntry, surface, summary)));
        }
    }

    private static TeamDriverInsightVm MapToVm(WeekendDriverDebriefEntry entry)
    {
        var latestInsight = entry.ObservabilityState.ReportState.LatestInsights.FirstOrDefault();
        DriverReportWarningFlag? warning = entry.ObservabilityState.ReportState.ActiveWarnings.Count > 0
            ? entry.ObservabilityState.ReportState.ActiveWarnings[0]
            : null;

        return new TeamDriverInsightVm(
            entry.DriverPageId,
            entry.DriverName,
            latestInsight?.Title ?? "Latest Insight",
            latestInsight?.Headline ?? "No current driver insight is available.",
            entry.ObservabilityState.ReportState.LatestInsights.Any(insight => insight.IsNew),
            entry.ObservabilityState.BeliefState.OverallKnowledgeRating.ToString("P0"),
            warning is null ? null : FormatWarning(warning.Value),
            warning is null ? "Info" : "Warning",
            entry.ObservabilityState.ReportState.UnreadInsightFlags.Take(2).Select(FormatInsightFlag).ToList(),
            (latestInsight?.SourceBadges ?? []).Select(FormatSourceBadge).ToList(),
            entry.ObservabilityState.ReportState.LatestInsights
                .Take(3)
                .Select(summary => new DriverInsightItemVm(
                    summary.Title,
                    summary.Headline,
                    summary.Severity == DriverInsightSeverity.Warning ? "Warning" : "Info",
                    summary.IsNew,
                    summary.SourceBadges.Select(FormatSourceBadge).ToList()))
                .ToList());
    }

    private static string FormatSourceBadge(DriverObservationSourceType sourceType) => sourceType switch
    {
        DriverObservationSourceType.Qualifying => "Qualifying",
        DriverObservationSourceType.RaceSession => "Race",
        DriverObservationSourceType.WetSession => "Wet",
        DriverObservationSourceType.RacecraftEvent => "Battles",
        DriverObservationSourceType.EngineerFeedback => "Engineer",
        DriverObservationSourceType.SessionCarryover => "Carryover",
        DriverObservationSourceType.OfficialResult => "Outcome",
        DriverObservationSourceType.Scouting => "Scouting",
        _ => sourceType.ToString()
    };

    private static string FormatInsightFlag(DriverInsightFlag flag) => flag switch
    {
        DriverInsightFlag.PaceReadUnlocked => "Pace Read",
        DriverInsightFlag.SetupReadUnlocked => "Setup Read",
        DriverInsightFlag.WetReadUnlocked => "Wet Read",
        DriverInsightFlag.PressureReadUnlocked => "Pressure Read",
        DriverInsightFlag.MixedSignalsDetected => "Mixed Signals",
        DriverInsightFlag.StrongCarryoverRead => "Carryover Read",
        _ => flag.ToString()
    };

    private static string FormatWarning(DriverReportWarningFlag warning) => warning switch
    {
        DriverReportWarningFlag.LowEvidence => "Evidence is still limited.",
        DriverReportWarningFlag.MixedSignals => "Recent samples point in different directions.",
        DriverReportWarningFlag.StaleEvidence => "Some reads are already losing freshness.",
        DriverReportWarningFlag.NoWetData => "Wet running is still largely unknown.",
        DriverReportWarningFlag.ConfoundedSetup => "Setup evidence is still confounded by context.",
        DriverReportWarningFlag.SparseRacecraftSample => "Racecraft evidence remains sparse.",
        _ => warning.ToString()
    };
}
