using GrandPrixTycoon.Domain.Simulation.Drivers;

namespace GrandPrixTycoon.Application.Game.Drivers;

public static class DriverStep8PersistenceSchemaVersions
{
    public const int ObservabilityState = 1;
    public const int DynamicState = 1;
}

public sealed record PersistedDriverObservabilitySnapshot(
    int ObserverOrganizationId,
    long DriverPageId,
    string DriverName,
    DriverObservabilityState ObservabilityState,
    int SchemaVersion,
    DateTimeOffset UpdatedAtUtc);

public sealed record PersistedDriverDynamicStateSnapshot(
    long DriverPageId,
    DriverDynamicState DynamicState,
    int SchemaVersion,
    DateTimeOffset UpdatedAtUtc);
