using GrandPrixTycoon.Application.Game.Drivers;
using GrandPrixTycoon.Domain.ChampionshipRules;
using GrandPrixTycoon.Domain.Simulation.Drivers;
using GrandPrixTycoon.Infrastructure.Drivers;
using GrandPrixTycoon.Tests.Support;
using Microsoft.Data.Sqlite;

namespace GrandPrixTycoon.Tests.Integration.Infrastructure.Drivers;

public sealed class SqliteDriverStep8StateRepositoryTests
{
    [Fact]
    public async Task UpsertObservabilityStateAsync_RoundTripsEvidenceBeliefReportingAndDeliveryState()
    {
        using var fixture = new TestGameStateDatabase();
        var repository = new SqliteDriverStep8StateRepository(fixture.Database);
        var gameId = Guid.NewGuid();
        var snapshot = CreateObservabilitySnapshot();

        await repository.UpsertObservabilityStateAsync(gameId, snapshot);

        var loaded = await repository.GetObservabilityStateAsync(gameId, snapshot.ObserverOrganizationId, snapshot.DriverPageId);

        Assert.NotNull(loaded);
        Assert.Equal(snapshot.DriverName, loaded!.DriverName);
        Assert.Equal(snapshot.ObservabilityState.VisibilityFlags, loaded.ObservabilityState.VisibilityFlags);
        Assert.Equal(
            snapshot.ObservabilityState.BeliefState.OverallKnowledgeRating,
            loaded.ObservabilityState.BeliefState.OverallKnowledgeRating);
        Assert.Equal(
            snapshot.ObservabilityState.EvidenceLog.AggregateCounters,
            loaded.ObservabilityState.EvidenceLog.AggregateCounters);
        Assert.Single(loaded.ObservabilityState.EvidenceLog.Items);
        Assert.Equal(
            snapshot.ObservabilityState.EvidenceLog.Items[0].ProvenanceSummary,
            loaded.ObservabilityState.EvidenceLog.Items[0].ProvenanceSummary);
        Assert.Equal(
            snapshot.ObservabilityState.ReportState.ActiveWarnings,
            loaded.ObservabilityState.ReportState.ActiveWarnings);
        Assert.Equal(
            snapshot.ObservabilityState.ReportState.UnreadInsightFlags,
            loaded.ObservabilityState.ReportState.UnreadInsightFlags);
        Assert.Single(loaded.ObservabilityState.ReportState.DeliveryRecords);
        Assert.Equal(
            snapshot.ObservabilityState.ReportState.DeliveryRecords[0].ContentHash,
            loaded.ObservabilityState.ReportState.DeliveryRecords[0].ContentHash);
        Assert.Single(loaded.ObservabilityState.ReportState.LatestInsights);
        Assert.Equal(
            snapshot.ObservabilityState.ReportState.LatestInsights[0].Title,
            loaded.ObservabilityState.ReportState.LatestInsights[0].Title);
    }

    [Fact]
    public async Task UpsertDynamicStatesAsync_RoundTripsDynamicStateAndLeavesTransientBoundaryUnpersisted()
    {
        using var fixture = new TestGameStateDatabase();
        var repository = new SqliteDriverStep8StateRepository(fixture.Database);
        var gameId = Guid.NewGuid();
        var observabilitySnapshot = CreateObservabilitySnapshot();
        var dynamicSnapshot = CreateDynamicSnapshot();

        await repository.UpsertObservabilityStateAsync(gameId, observabilitySnapshot);
        await repository.UpsertDynamicStatesAsync(gameId, [dynamicSnapshot]);

        var loadedDynamics = await repository.GetDynamicStatesAsync(gameId, [dynamicSnapshot.DriverPageId]);
        var loadedDynamic = Assert.Single(loadedDynamics);
        Assert.Equal(dynamicSnapshot.DynamicState, loadedDynamic.Value.DynamicState);

        await fixture.Database.EnsureCreatedAsync(gameId);
        await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = fixture.Database.GetDatabasePath(gameId),
            Mode = SqliteOpenMode.ReadWrite
        }.ToString());
        await connection.OpenAsync();

        await using var observabilityCommand = new SqliteCommand(
            "SELECT state_json FROM driver_observability_state WHERE observer_organization_id = @observerOrganizationId AND driver_page_id = @driverPageId",
            connection);
        observabilityCommand.Parameters.AddWithValue("@observerOrganizationId", observabilitySnapshot.ObserverOrganizationId);
        observabilityCommand.Parameters.AddWithValue("@driverPageId", observabilitySnapshot.DriverPageId);
        var observabilityJson = (string?)await observabilityCommand.ExecuteScalarAsync();

        await using var dynamicCommand = new SqliteCommand(
            "SELECT state_json FROM driver_dynamic_state WHERE driver_page_id = @driverPageId",
            connection);
        dynamicCommand.Parameters.AddWithValue("@driverPageId", dynamicSnapshot.DriverPageId);
        var dynamicJson = (string?)await dynamicCommand.ExecuteScalarAsync();

        Assert.NotNull(observabilityJson);
        Assert.NotNull(dynamicJson);
        Assert.DoesNotContain("profileTruth", observabilityJson!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("dynamicState", observabilityJson!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("beliefEstimateState", observabilityJson!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("relationshipState", dynamicJson!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("familiarityState", dynamicJson!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("weekendWeatherTruth", dynamicJson!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("wetSkill", observabilityJson!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("overtakeSkill", dynamicJson!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("defenseSkill", dynamicJson!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("trafficSkill", dynamicJson!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("startSkill", dynamicJson!, StringComparison.OrdinalIgnoreCase);

        await using var tablesCommand = new SqliteCommand(
            "SELECT name FROM sqlite_master WHERE type = 'table' AND name LIKE '%step8%' OR name LIKE '%weather%'",
            connection);
        await using var reader = await tablesCommand.ExecuteReaderAsync();
        var tables = new List<string>();
        while (await reader.ReadAsync())
        {
            tables.Add(reader.GetString(0));
        }

        Assert.DoesNotContain(tables, table => table.Contains("step8_bridge", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(tables, table => table.Contains("session_race_state", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(tables, table => table.Contains("weather_truth", StringComparison.OrdinalIgnoreCase));
    }

    private static PersistedDriverDynamicStateSnapshot CreateDynamicSnapshot() =>
        new(
            44,
            new DriverDynamicState(
                new ConfidenceState(78d, 5d, 74d, 4d),
                new MoraleState(67d, 3d, 66d, 65d),
                new PressureState(34d, 2d, 1d),
                new FormState(73d, 4d),
                new AvailabilityState(18d, 12d)),
            DriverStep8PersistenceSchemaVersions.DynamicState,
            new DateTimeOffset(2026, 7, 6, 12, 0, 0, TimeSpan.Zero));

    private static PersistedDriverObservabilitySnapshot CreateObservabilitySnapshot()
    {
        var estimate = new BeliefEstimate(
            EstimatedValue: 0.70d,
            Confidence: 0.62d,
            Freshness: 0.80d,
            Breadth: 0.52d,
            EvidenceWeight: 1.0d,
            LastMeaningfulUpdateTimestamp: new DateTimeOffset(2026, 7, 5, 18, 0, 0, TimeSpan.Zero),
            PrimarySources: [DriverObservationSourceType.RacecraftEvent, DriverObservationSourceType.WetSession],
            LockedForDisplay: true);
        var state = new DriverObservabilityState(
            DriverPageId: 44,
            ObserverOrganizationId: 12,
            KnowledgeVersion: 1,
            LastGlobalBeliefUpdateTimestamp: new DateTimeOffset(2026, 7, 5, 18, 0, 0, TimeSpan.Zero),
            LastReportGenerationTimestamp: new DateTimeOffset(2026, 7, 5, 18, 0, 0, TimeSpan.Zero),
            BeliefState: new DriverObservabilityBeliefState(
                new DriverProfileBeliefBlock(estimate, estimate),
                new DriverBehaviorBeliefBlock(estimate, estimate, estimate),
                new DriverMentalBeliefBlock(estimate, estimate, estimate),
                new DriverRelationshipBeliefBlock(estimate, estimate),
                new DriverContextBeliefBlock(estimate, estimate),
                OverallKnowledgeRating: 0.64d),
            EvidenceLog: new DriverEvidenceLedger(
                Items:
                [
                    new DriverEvidenceItem(
                        Guid.Parse("11111111-1111-1111-1111-111111111111"),
                        DriverPageId: 44,
                        ObserverOrganizationId: 12,
                        SourceType: DriverObservationSourceType.RacecraftEvent,
                        TimestampUtc: new DateTimeOffset(2026, 7, 5, 12, 0, 0, TimeSpan.Zero),
                        SessionType: SessionType.FeatureRace,
                        Round: 1,
                        TrackId: 14,
                        SurfaceStateClass: SurfaceStateClass.Damp,
                        SampleContext: new DriverEvidenceSampleContext(0.6d, 0.55d, 0.5d, 0.58d, 0.62d, 0.35d, 0.7d, 0.8d),
                        ObservedDomains: [DriverObservableDomain.RacecraftBehavior, DriverObservableDomain.PressureHandling],
                        SignalStrength: 0.7d,
                        SignalDirection: 0.4d,
                        NoiseLevel: 0.2d,
                        Reliability: 0.72d,
                        Novelty: 0.68d,
                        SourceQualityModifier: 0.75d,
                        NotesTagSet: ["battle", "pressure"],
                        ProvenanceSummary: "Test provenance")
                ],
                AggregateCounters: new DriverEvidenceAggregateCounters(1, 0, 1, 1, 0, 0, 1, 0),
                LastDecayPassTimestamp: new DateTimeOffset(2026, 7, 5, 18, 0, 0, TimeSpan.Zero),
                LastAggregationPassTimestamp: new DateTimeOffset(2026, 7, 5, 18, 0, 0, TimeSpan.Zero)),
            ReportState: new DriverReportingState(
                LastDeliveredReportHashes: ["hash-pressure"],
                LastKnownNarrativeSummaries: new Dictionary<DriverReportTopic, string>
                {
                    [DriverReportTopic.PressureRead] = "Current evidence still backs a strong pressure handling impression."
                },
                ActiveWarnings: [DriverReportWarningFlag.MixedSignals],
                UnreadInsightFlags: [DriverInsightFlag.PressureReadUnlocked],
                DeliveryRecords:
                [
                    new DriverReportDeliveryRecord(
                        DriverReportDeliverySurface.TeamOverview,
                        DriverReportType.PressureRead,
                        "hash-pressure",
                        Round: 1,
                        Priority: 95,
                        DeliveredAtUtc: new DateTimeOffset(2026, 7, 5, 18, 1, 0, TimeSpan.Zero),
                        WasNew: true)
                ],
                LatestInsights:
                [
                    new DriverLatestInsightSummary(
                        DriverReportType.PressureRead,
                        DriverReportTopic.PressureRead,
                        "Pressure Read",
                        "Current evidence still backs a strong pressure handling impression.",
                        "hash-pressure",
                        DriverInsightSeverity.Warning,
                        Priority: 95,
                        IsNew: true,
                        SourceBadges: [DriverObservationSourceType.RacecraftEvent],
                        InsightFlags: [DriverInsightFlag.PressureReadUnlocked],
                        WarningFlags: [DriverReportWarningFlag.MixedSignals])
                ]),
            VisibilityFlags: new DriverVisibilityFlags(true, true, true, true, true, true, false, false, true));

        return new PersistedDriverObservabilitySnapshot(
            ObserverOrganizationId: 12,
            DriverPageId: 44,
            DriverName: "Test Driver",
            ObservabilityState: state,
            SchemaVersion: DriverStep8PersistenceSchemaVersions.ObservabilityState,
            UpdatedAtUtc: new DateTimeOffset(2026, 7, 5, 18, 2, 0, TimeSpan.Zero));
    }
}
