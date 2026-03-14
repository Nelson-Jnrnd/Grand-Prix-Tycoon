using GrandPrixTycoon.Application.Tracks.Layouts;

namespace GrandPrixTycoon.TrackLayoutTool.Services;

public sealed class RasterImportReviewState
{
    private readonly RasterImageProcessingService _imageProcessingService;
    private readonly RasterCenterlineExtractionService _centerlineExtractionService;
    private readonly ITrackGeometryRasterExtractionValidator _validator;
    private readonly ITrackGeometryImportPointSimplifier _pointSimplifier;

    public RasterImportReviewState(
        RasterImageProcessingService imageProcessingService,
        RasterCenterlineExtractionService centerlineExtractionService,
        ITrackGeometryRasterExtractionValidator validator,
        ITrackGeometryImportPointSimplifier pointSimplifier)
    {
        _imageProcessingService = imageProcessingService;
        _centerlineExtractionService = centerlineExtractionService;
        _validator = validator;
        _pointSimplifier = pointSimplifier;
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

        var simplifiedPoints = _pointSimplifier.Simplify(
            candidate.Points,
            candidate.IsClosedLoop,
            tolerance: 1.5d,
            maxPointCount: 240);

        var importResult = new TrackGeometryImportResult
        {
            SourceType = TrackGeometryImportSourceType.RasterExtracted,
            CoordinateSpace = TrackGeometryImportCoordinateSpace.ImagePixels,
            IsClosedLoop = candidate.IsClosedLoop,
            LapLengthMeters = lapLengthMeters,
            StartFinishHint = startFinishHint,
            SourceName = sourceName,
            SourceAttribution = sourceAttribution,
            Notes = notes,
            Points = simplifiedPoints
        };

        var validation = _validator.Validate(request, importResult);
        importResult = importResult with
        {
            Issues = candidate.Issues
                .Concat(validation.Issues)
                .OrderByDescending(x => x.Severity)
                .ToList()
        };

        return new RasterImportPreviewState(processedImage, candidate, importResult);
    }
}
