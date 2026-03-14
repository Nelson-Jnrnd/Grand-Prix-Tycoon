using GrandPrixTycoon.Application.Tracks.Layouts;

namespace GrandPrixTycoon.TrackLayoutTool.Services;

public sealed class RasterImportReviewState
{
    private readonly RasterImageProcessingService _imageProcessingService;
    private readonly RasterCenterlineExtractionService _centerlineExtractionService;
    private readonly ITrackGeometryRasterExtractionValidator _validator;
    private readonly ITrackGeometryImportPointSimplifier _pointSimplifier;
    private readonly RasterImportCleanupService _cleanupService;
    private readonly RasterImportSmoothingService _smoothingService;

    public RasterImportReviewState(
        RasterImageProcessingService imageProcessingService,
        RasterCenterlineExtractionService centerlineExtractionService,
        ITrackGeometryRasterExtractionValidator validator,
        ITrackGeometryImportPointSimplifier pointSimplifier,
        RasterImportCleanupService cleanupService,
        RasterImportSmoothingService smoothingService)
    {
        _imageProcessingService = imageProcessingService;
        _centerlineExtractionService = centerlineExtractionService;
        _validator = validator;
        _pointSimplifier = pointSimplifier;
        _cleanupService = cleanupService;
        _smoothingService = smoothingService;
    }

    public RasterImportPreviewState Refresh(
        TrackGeometryRasterImportRequest request,
        TrackGeometryImportStartFinishHint? startFinishHint,
        string? sourceName,
        string? sourceAttribution,
        string? notes,
        double? lapLengthMeters)
    {
        ArgumentNullException.ThrowIfNull(request);

        var sourceImage = _imageProcessingService.LoadSourceImage(request.SourcePath);
        var processedImage = _imageProcessingService.Process(sourceImage, request.Preprocess);
        var candidate = _centerlineExtractionService.Extract(
            processedImage,
            request.ExtractionMode,
            request.PreferredLoopDirection,
            startFinishHint);

        var importResult = BuildImportResult(
            request,
            candidate.Points,
            candidate.IsClosedLoop,
            candidate.Diagnostics,
            candidate.Issues,
            startFinishHint,
            sourceName,
            sourceAttribution,
            notes,
            lapLengthMeters);

        return new RasterImportPreviewState(processedImage, candidate, importResult);
    }

    public RasterImportPreviewState RemoveSelectedRange(
        TrackGeometryRasterImportRequest request,
        RasterImportPreviewState previewState,
        int startIndex,
        int endIndex,
        TrackGeometryImportStartFinishHint? startFinishHint,
        string? sourceName,
        string? sourceAttribution,
        string? notes,
        double? lapLengthMeters)
    {
        ArgumentNullException.ThrowIfNull(previewState);

        var updatedPoints = _cleanupService.RemoveSelectedRange(
            previewState.ImportResult.Points,
            startIndex,
            endIndex,
            previewState.ImportResult.IsClosedLoop);

        return RebuildEditedPreview(
            request,
            previewState,
            updatedPoints,
            previewState.ImportResult.IsClosedLoop,
            startFinishHint,
            sourceName,
            sourceAttribution,
            notes,
            lapLengthMeters);
    }

    public RasterImportPreviewState InsertPointAtSegment(
        TrackGeometryRasterImportRequest request,
        RasterImportPreviewState previewState,
        int segmentStartIndex,
        TrackGeometryImportPoint point,
        TrackGeometryImportStartFinishHint? startFinishHint,
        string? sourceName,
        string? sourceAttribution,
        string? notes,
        double? lapLengthMeters)
    {
        ArgumentNullException.ThrowIfNull(previewState);
        ArgumentNullException.ThrowIfNull(point);

        var updatedPoints = _cleanupService.InsertPointAtSegment(
            previewState.ImportResult.Points,
            segmentStartIndex,
            point.X,
            point.Y,
            previewState.ImportResult.IsClosedLoop);

        return RebuildEditedPreview(
            request,
            previewState,
            updatedPoints,
            previewState.ImportResult.IsClosedLoop,
            startFinishHint,
            sourceName,
            sourceAttribution,
            notes,
            lapLengthMeters);
    }

    public RasterImportPreviewState MovePoint(
        TrackGeometryRasterImportRequest request,
        RasterImportPreviewState previewState,
        int pointIndex,
        TrackGeometryImportPoint point,
        TrackGeometryImportStartFinishHint? startFinishHint,
        string? sourceName,
        string? sourceAttribution,
        string? notes,
        double? lapLengthMeters)
    {
        ArgumentNullException.ThrowIfNull(previewState);
        ArgumentNullException.ThrowIfNull(point);

        var updatedPoints = _cleanupService.MovePoint(
            previewState.ImportResult.Points,
            pointIndex,
            point.X,
            point.Y,
            previewState.ImportResult.IsClosedLoop);

        return RebuildEditedPreview(
            request,
            previewState,
            updatedPoints,
            previewState.ImportResult.IsClosedLoop,
            startFinishHint,
            sourceName,
            sourceAttribution,
            notes,
            lapLengthMeters);
    }

    public RasterImportPreviewState PreviewMovePoint(
        RasterImportPreviewState previewState,
        int pointIndex,
        TrackGeometryImportPoint point)
    {
        ArgumentNullException.ThrowIfNull(previewState);
        ArgumentNullException.ThrowIfNull(point);

        var updatedPoints = _cleanupService.MovePoint(
            previewState.ImportResult.Points,
            pointIndex,
            point.X,
            point.Y,
            previewState.ImportResult.IsClosedLoop);

        var importResult = previewState.ImportResult with
        {
            Points = updatedPoints
        };

        var editedCandidate = previewState.Candidate with
        {
            Points = updatedPoints,
            IsClosedLoop = previewState.ImportResult.IsClosedLoop,
            Issues = previewState.Candidate.Issues
        };

        return previewState with
        {
            Candidate = editedCandidate,
            ImportResult = importResult
        };
    }

    public RasterImportPreviewState PreviewSmoothPoints(
        RasterImportPreviewState previewState,
        double strength)
    {
        ArgumentNullException.ThrowIfNull(previewState);

        var smoothedPoints = _smoothingService.Smooth(
            previewState.ImportResult.Points,
            previewState.ImportResult.IsClosedLoop,
            strength);

        var importResult = previewState.ImportResult with
        {
            Points = smoothedPoints
        };

        var editedCandidate = previewState.Candidate with
        {
            Points = smoothedPoints,
            IsClosedLoop = previewState.ImportResult.IsClosedLoop,
            Issues = previewState.Candidate.Issues
        };

        return previewState with
        {
            Candidate = editedCandidate,
            ImportResult = importResult
        };
    }

    public RasterImportPreviewState ApplySmoothedPoints(
        TrackGeometryRasterImportRequest request,
        RasterImportPreviewState previewState,
        double strength,
        TrackGeometryImportStartFinishHint? startFinishHint,
        string? sourceName,
        string? sourceAttribution,
        string? notes,
        double? lapLengthMeters)
    {
        ArgumentNullException.ThrowIfNull(previewState);

        var smoothedPoints = _smoothingService.Smooth(
            previewState.ImportResult.Points,
            previewState.ImportResult.IsClosedLoop,
            strength);

        return RebuildEditedPreview(
            request,
            previewState,
            smoothedPoints,
            previewState.ImportResult.IsClosedLoop,
            startFinishHint,
            sourceName,
            sourceAttribution,
            notes,
            lapLengthMeters,
            simplifyPoints: false);
    }

    public RasterImportPreviewState DeleteSelectedPoints(
        TrackGeometryRasterImportRequest request,
        RasterImportPreviewState previewState,
        IReadOnlyCollection<int> selectedIndexes,
        TrackGeometryImportStartFinishHint? startFinishHint,
        string? sourceName,
        string? sourceAttribution,
        string? notes,
        double? lapLengthMeters)
    {
        ArgumentNullException.ThrowIfNull(previewState);

        var updatedPoints = _cleanupService.DeleteSelectedPoints(
            previewState.ImportResult.Points,
            selectedIndexes,
            previewState.ImportResult.IsClosedLoop);

        return RebuildEditedPreview(
            request,
            previewState,
            updatedPoints,
            previewState.ImportResult.IsClosedLoop,
            startFinishHint,
            sourceName,
            sourceAttribution,
            notes,
            lapLengthMeters);
    }

    public RasterImportPreviewState DeleteTailToNearestEndpoint(
        TrackGeometryRasterImportRequest request,
        RasterImportPreviewState previewState,
        int selectedIndex,
        TrackGeometryImportStartFinishHint? startFinishHint,
        string? sourceName,
        string? sourceAttribution,
        string? notes,
        double? lapLengthMeters)
    {
        ArgumentNullException.ThrowIfNull(previewState);

        var updatedPoints = _cleanupService.DeleteTailToNearestEndpoint(
            previewState.ImportResult.Points,
            selectedIndex);

        return RebuildEditedPreview(
            request,
            previewState,
            updatedPoints,
            false,
            startFinishHint,
            sourceName,
            sourceAttribution,
            notes,
            lapLengthMeters);
    }

    public RasterImportPreviewState CloseLoop(
        TrackGeometryRasterImportRequest request,
        RasterImportPreviewState previewState,
        TrackGeometryImportStartFinishHint? startFinishHint,
        string? sourceName,
        string? sourceAttribution,
        string? notes,
        double? lapLengthMeters)
    {
        ArgumentNullException.ThrowIfNull(previewState);

        var closed = _cleanupService.CloseLoop(previewState.ImportResult.Points);
        return RebuildEditedPreview(
            request,
            previewState,
            closed.Points,
            closed.IsClosedLoop,
            startFinishHint,
            sourceName,
            sourceAttribution,
            notes,
            lapLengthMeters);
    }

    private RasterImportPreviewState RebuildEditedPreview(
        TrackGeometryRasterImportRequest request,
        RasterImportPreviewState previewState,
        IReadOnlyList<TrackGeometryImportPoint> editedPoints,
        bool isClosedLoop,
        TrackGeometryImportStartFinishHint? startFinishHint,
        string? sourceName,
        string? sourceAttribution,
        string? notes,
        double? lapLengthMeters,
        bool simplifyPoints = true)
    {
        var importResult = BuildImportResult(
            request,
            editedPoints,
            isClosedLoop,
            previewState.ImportResult.RasterDiagnostics,
            [],
            startFinishHint,
            sourceName,
            sourceAttribution,
            notes,
            lapLengthMeters,
            simplifyPoints);

        var editedCandidate = previewState.Candidate with
        {
            Points = importResult.Points,
            IsClosedLoop = isClosedLoop,
            Issues = importResult.Issues
        };

        return previewState with
        {
            Candidate = editedCandidate,
            ImportResult = importResult
        };
    }

    private TrackGeometryImportResult BuildImportResult(
        TrackGeometryRasterImportRequest request,
        IReadOnlyList<TrackGeometryImportPoint> points,
        bool isClosedLoop,
        TrackGeometryRasterExtractionDiagnostics? diagnostics,
        IReadOnlyList<TrackLayoutIssue> baseIssues,
        TrackGeometryImportStartFinishHint? startFinishHint,
        string? sourceName,
        string? sourceAttribution,
        string? notes,
        double? lapLengthMeters,
        bool simplifyPoints = true)
    {
        var importedPoints = simplifyPoints
            ? _pointSimplifier.Simplify(
                points,
                isClosedLoop,
                tolerance: 1.5d,
                maxPointCount: 240)
            : points
                .Select((point, index) => new TrackGeometryImportPoint
                {
                    Sequence = index + 1,
                    X = point.X,
                    Y = point.Y
                })
                .ToList();

        var importResult = new TrackGeometryImportResult
        {
            SourceType = TrackGeometryImportSourceType.RasterExtracted,
            CoordinateSpace = TrackGeometryImportCoordinateSpace.ImagePixels,
            IsClosedLoop = isClosedLoop,
            RasterDiagnostics = diagnostics is null
                ? null
                : diagnostics with
                {
                    RequestedForegroundPolarity = request.Preprocess.ForegroundPolarity,
                    RawExtractedPointCount = diagnostics.RawExtractedPointCount > 0 ? diagnostics.RawExtractedPointCount : points.Count,
                    SimplifiedPointCount = importedPoints.Count
                },
            LapLengthMeters = lapLengthMeters,
            StartFinishHint = startFinishHint,
            SourceName = sourceName,
            SourceAttribution = sourceAttribution,
            Notes = notes,
            Points = importedPoints
        };

        var validation = _validator.Validate(request, importResult);
        var simplificationIssues = BuildSimplificationIssues(importResult);
        return importResult with
        {
            Issues = baseIssues
                .Concat(simplificationIssues)
                .Concat(validation.Issues)
                .OrderByDescending(x => x.Severity)
                .ThenBy(x => x.Code, StringComparer.Ordinal)
                .ToList()
        };
    }

    private static IReadOnlyList<TrackLayoutIssue> BuildSimplificationIssues(TrackGeometryImportResult importResult)
    {
        if (importResult.RasterDiagnostics is null)
            return [];

        var diagnostics = importResult.RasterDiagnostics;
        if (diagnostics.RawExtractedPointCount <= 0 || diagnostics.SimplifiedPointCount <= 0)
            return [];

        var issues = new List<TrackLayoutIssue>();
        var simplifiedRatio = diagnostics.SimplifiedPointCount / (double)Math.Max(1, diagnostics.RawExtractedPointCount);
        var pointFloor = importResult.IsClosedLoop
            ? TrackGeometryImportPointSimplifier.MinimumClosedLoopPointFloor
            : TrackGeometryImportPointSimplifier.MinimumOpenPathPointFloor;

        if (diagnostics.SimplifiedPointCount <= pointFloor)
        {
            issues.Add(new TrackLayoutIssue(
                TrackLayoutIssueSeverity.Warning,
                "Raster.Simplification.MinimumFloor",
                "Raster simplification hit the minimum safety floor. Review the candidate carefully before accepting it."));
        }

        if (diagnostics.RawExtractedPointCount >= 16 && simplifiedRatio <= 0.33d)
        {
            issues.Add(new TrackLayoutIssue(
                TrackLayoutIssueSeverity.Warning,
                "Raster.Simplification.Aggressive",
                $"Raster simplification reduced the candidate from {diagnostics.RawExtractedPointCount} points to {diagnostics.SimplifiedPointCount} points. Review the geometry before accepting it."));
        }

        return issues;
    }
}
