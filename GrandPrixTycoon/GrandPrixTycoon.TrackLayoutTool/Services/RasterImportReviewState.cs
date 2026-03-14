using GrandPrixTycoon.Application.Tracks.Layouts;

namespace GrandPrixTycoon.TrackLayoutTool.Services;

public sealed class RasterImportReviewState
{
    private readonly RasterImageProcessingService _imageProcessingService;
    private readonly RasterCenterlineExtractionService _centerlineExtractionService;
    private readonly ITrackGeometryRasterExtractionValidator _validator;
    private readonly ITrackGeometryImportPointSimplifier _pointSimplifier;
    private readonly RasterImportCleanupService _cleanupService;

    public RasterImportReviewState(
        RasterImageProcessingService imageProcessingService,
        RasterCenterlineExtractionService centerlineExtractionService,
        ITrackGeometryRasterExtractionValidator validator,
        ITrackGeometryImportPointSimplifier pointSimplifier,
        RasterImportCleanupService cleanupService)
    {
        _imageProcessingService = imageProcessingService;
        _centerlineExtractionService = centerlineExtractionService;
        _validator = validator;
        _pointSimplifier = pointSimplifier;
        _cleanupService = cleanupService;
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
        double? lapLengthMeters)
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
            lapLengthMeters);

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
        double? lapLengthMeters)
    {
        var simplifiedPoints = _pointSimplifier.Simplify(
            points,
            isClosedLoop,
            tolerance: 1.5d,
            maxPointCount: 240);

        var importResult = new TrackGeometryImportResult
        {
            SourceType = TrackGeometryImportSourceType.RasterExtracted,
            CoordinateSpace = TrackGeometryImportCoordinateSpace.ImagePixels,
            IsClosedLoop = isClosedLoop,
            RasterDiagnostics = diagnostics,
            LapLengthMeters = lapLengthMeters,
            StartFinishHint = startFinishHint,
            SourceName = sourceName,
            SourceAttribution = sourceAttribution,
            Notes = notes,
            Points = simplifiedPoints
        };

        var validation = _validator.Validate(request, importResult);
        return importResult with
        {
            Issues = baseIssues
                .Concat(validation.Issues)
                .OrderByDescending(x => x.Severity)
                .ThenBy(x => x.Code, StringComparer.Ordinal)
                .ToList()
        };
    }
}
