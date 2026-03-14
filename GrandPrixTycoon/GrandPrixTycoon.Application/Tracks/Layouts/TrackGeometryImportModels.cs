namespace GrandPrixTycoon.Application.Tracks.Layouts;

public static class TrackGeometryImportSchema
{
    public const int CurrentVersion = 1;
}

public sealed record TrackGeometryImportDocument
{
    public int SchemaVersion { get; init; } = TrackGeometryImportSchema.CurrentVersion;
    public TrackGeometryImportSourceType SourceType { get; init; } = TrackGeometryImportSourceType.PointList;
    public TrackGeometryImportCoordinateSpace CoordinateSpace { get; init; } = TrackGeometryImportCoordinateSpace.Normalized2D;
    public bool IsClosedLoop { get; init; } = true;
    public double? LapLengthMeters { get; init; }
    public TrackGeometryImportStartFinishHint? StartFinishHint { get; init; }
    public string? SourceName { get; init; }
    public string? SourceAttribution { get; init; }
    public string? Notes { get; init; }
    public IReadOnlyList<TrackGeometryImportPoint> Points { get; init; } = [];
}

public sealed record TrackGeometryImportPoint
{
    public int Sequence { get; init; }
    public double X { get; init; }
    public double Y { get; init; }
}

public sealed record TrackGeometryImportStartFinishHint
{
    public double X { get; init; }
    public double Y { get; init; }
}

public enum TrackGeometryImportSourceType
{
    PointList,
    RasterExtracted,
    VectorFlattened
}

public enum TrackGeometryImportCoordinateSpace
{
    Normalized2D,
    ImagePixels
}

public sealed record TrackGeometryImportValidationResult(
    IReadOnlyList<TrackLayoutIssue> Issues)
{
    public bool HasErrors => Issues.Any(x => x.Severity == TrackLayoutIssueSeverity.Error);
    public bool HasWarnings => Issues.Any(x => x.Severity == TrackLayoutIssueSeverity.Warning);
}

public sealed record TrackGeometryImportResult
{
    public TrackGeometryImportSourceType SourceType { get; init; } = TrackGeometryImportSourceType.PointList;
    public TrackGeometryImportCoordinateSpace CoordinateSpace { get; init; } = TrackGeometryImportCoordinateSpace.Normalized2D;
    public bool IsClosedLoop { get; init; } = true;
    public double? LapLengthMeters { get; init; }
    public TrackGeometryImportStartFinishHint? StartFinishHint { get; init; }
    public string? SourceName { get; init; }
    public string? SourceAttribution { get; init; }
    public string? Notes { get; init; }
    public IReadOnlyList<TrackGeometryImportPoint> Points { get; init; } = [];
    public IReadOnlyList<TrackLayoutIssue> Issues { get; init; } = [];
}
