using GrandPrixTycoon.Application.Game.RaceWeekend;

namespace GrandPrixTycoon.Application.Tracks.Layouts;

public static class TrackLayoutSchema
{
    public const int CurrentVersion = 1;
    public const string CoordinateSpaceNormalized2D = "Normalized2D";
}

public sealed record TrackLayoutDocument
{
    public int SchemaVersion { get; init; } = TrackLayoutSchema.CurrentVersion;
    public string LayoutId { get; init; } = string.Empty;
    public int TrackId { get; init; }
    public string VariantSlug { get; init; } = string.Empty;
    public string TrackName { get; init; } = string.Empty;
    public string VariantName { get; init; } = string.Empty;
    public double LapLengthMeters { get; init; }
    public double StartFinishDistanceMeters { get; init; }
    public string? Country { get; init; }
    public string? Locality { get; init; }
    public TrackLayoutGeometry Geometry { get; init; } = new();
    public IReadOnlyList<TrackLayoutMinisector> Minisectors { get; init; } = [];
    public IReadOnlyList<TrackLayoutMarker>? Markers { get; init; }
    public TrackLayoutAuthoringMetadata? AuthoringMetadata { get; init; }
}

public sealed record TrackLayoutGeometry
{
    public string CoordinateSpace { get; init; } = TrackLayoutSchema.CoordinateSpaceNormalized2D;
    public bool IsClosedLoop { get; init; } = true;
    public IReadOnlyList<TrackLayoutPoint> Points { get; init; } = [];
}

public sealed record TrackLayoutPoint
{
    public int Sequence { get; init; }
    public double X { get; init; }
    public double Y { get; init; }
    public double DistanceMeters { get; init; }
}

public sealed record TrackLayoutMinisector
{
    public int Sequence { get; init; }
    public string Label { get; init; } = string.Empty;
    public double StartDistanceMeters { get; init; }
    public double EndDistanceMeters { get; init; }
    public MinisectorPhase Phase { get; init; }
    public MinisectorSpeedClass SpeedClass { get; init; }
    public double TireStress { get; init; }
    public double ReliabilityStress { get; init; }
    public double EnergyRelevance { get; init; }
    public string? Notes { get; init; }
}

public sealed record TrackLayoutMarker
{
    public int Sequence { get; init; }
    public string Label { get; init; } = string.Empty;
    public string? Kind { get; init; }
    public double DistanceMeters { get; init; }
    public string? Notes { get; init; }
}

public sealed record TrackLayoutAuthoringMetadata
{
    public string? Source { get; init; }
    public string? Notes { get; init; }
    public string? Author { get; init; }
    public DateTimeOffset? LastModifiedUtc { get; init; }
}

public enum TrackLayoutIssueSeverity
{
    Warning,
    Error
}

public sealed record TrackLayoutIssue(
    TrackLayoutIssueSeverity Severity,
    string Code,
    string Message,
    string? Path = null);

public sealed record TrackLayoutValidationResult(
    IReadOnlyList<TrackLayoutIssue> Issues)
{
    public bool HasErrors => Issues.Any(x => x.Severity == TrackLayoutIssueSeverity.Error);
    public bool HasWarnings => Issues.Any(x => x.Severity == TrackLayoutIssueSeverity.Warning);
}

public sealed record TrackLayoutProjectionPoint(
    double X,
    double Y,
    double GeometryDistanceMeters,
    double LapDistanceMeters);
