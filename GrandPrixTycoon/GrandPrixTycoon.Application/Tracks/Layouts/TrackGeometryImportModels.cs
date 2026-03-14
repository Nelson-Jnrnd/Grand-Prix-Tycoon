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
    public TrackGeometryRasterExtractionDiagnostics? RasterDiagnostics { get; init; }
    public double? LapLengthMeters { get; init; }
    public TrackGeometryImportStartFinishHint? StartFinishHint { get; init; }
    public string? SourceName { get; init; }
    public string? SourceAttribution { get; init; }
    public string? Notes { get; init; }
    public IReadOnlyList<TrackGeometryImportPoint> Points { get; init; } = [];
    public IReadOnlyList<TrackLayoutIssue> Issues { get; init; } = [];
}

public sealed record TrackGeometryRasterExtractionDiagnostics
{
    public TrackGeometryRasterExtractionFamily ExtractionFamily { get; init; } = TrackGeometryRasterExtractionFamily.SingleStroke;
    public int InitialComponentCount { get; init; }
    public int CandidateComponentCount { get; init; }
    public int MedialAxisPixelCount { get; init; }
    public int InitialBranchNodeCount { get; init; }
    public int InitialEndpointCount { get; init; }
    public int FinalBranchNodeCount { get; init; }
    public int FinalEndpointCount { get; init; }
    public int PrunedLeafPathCount { get; init; }
    public int PrunedPixelCount { get; init; }
    public bool GapAutoBridged { get; init; }
    public double? GapBridgeDistance { get; init; }
    public int SelectedComponentPixelCount { get; init; }
    public int SelectedComponentBorderTouchCount { get; init; }
    public double SelectedComponentBorderTouchRatio { get; init; }
    public double SelectedComponentBoundingBoxCoverage { get; init; }
    public int RawExtractedPointCount { get; init; }
    public int FinalResampledPointCount { get; init; }
    public int SimplifiedPointCount { get; init; }
    public double MeanLocalRadius { get; init; }
    public double MinLocalRadius { get; init; }
    public double MaxLocalRadius { get; init; }
    public int RadiusAwarePrunedBranchCount { get; init; }
    public double DominantCycleScore { get; init; }
    public bool AlphaMaskApplied { get; init; }
    public double TransparentPixelRatio { get; init; }
    public TrackGeometryRasterForegroundPolarity RequestedForegroundPolarity { get; init; }
    public TrackGeometryRasterForegroundPolarity AppliedForegroundPolarity { get; init; }
}

public sealed record TrackGeometryRasterImportRequest
{
    public string SourcePath { get; init; } = string.Empty;
    public TrackGeometryRasterPreprocessOptions Preprocess { get; init; } = new();
    public TrackGeometryRasterExtractionMode ExtractionMode { get; init; } = TrackGeometryRasterExtractionMode.SingleStroke;
    public TrackGeometryImportLoopDirection PreferredLoopDirection { get; init; } = TrackGeometryImportLoopDirection.Auto;
    public bool AllowOpenScaffold { get; init; }
}

public sealed record TrackGeometryRasterPreprocessOptions
{
    public int CropLeft { get; init; }
    public int CropTop { get; init; }
    public int? CropWidth { get; init; }
    public int? CropHeight { get; init; }
    public double RotationDegrees { get; init; }
    public bool InvertColors { get; init; }
    public double Threshold { get; init; } = 0.5d;
    public double BrightnessScale { get; init; } = 1d;
    public TrackGeometryRasterForegroundPolarity ForegroundPolarity { get; init; } = TrackGeometryRasterForegroundPolarity.Auto;
    public byte AlphaThreshold { get; init; } = 16;
}

public enum TrackGeometryRasterExtractionMode
{
    Auto,
    SingleStroke,
    TrackBand
}

public enum TrackGeometryRasterForegroundPolarity
{
    Auto,
    DarkForeground,
    LightForeground
}

public enum TrackGeometryRasterExtractionFamily
{
    SingleStroke,
    TrackBandMedialAxis
}

public enum TrackGeometryImportLoopDirection
{
    Auto,
    Clockwise,
    CounterClockwise
}

public sealed record TrackGeometryRasterExtractionValidationResult(
    IReadOnlyList<TrackLayoutIssue> Issues)
{
    public bool HasErrors => Issues.Any(x => x.Severity == TrackLayoutIssueSeverity.Error);
    public bool HasWarnings => Issues.Any(x => x.Severity == TrackLayoutIssueSeverity.Warning);
}
