using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Application.Tracks.Layouts;

public interface ITrackLayoutSerializer
{
    string Serialize(TrackLayoutDocument document);
    TrackLayoutDocument Deserialize(string json);
    Task<TrackLayoutDocument> LoadAsync(string path, CancellationToken ct = default);
    Task SaveAsync(string path, TrackLayoutDocument document, CancellationToken ct = default);
}

public interface ITrackGeometryImportSerializer
{
    TrackGeometryImportDocument Deserialize(string json);
    Task<TrackGeometryImportDocument> LoadAsync(string path, CancellationToken ct = default);
}

public interface ITrackGeometryImportValidator
{
    Task<TrackGeometryImportValidationResult> ValidateAsync(
        TrackGeometryImportDocument document,
        CancellationToken ct = default);
}

public interface ITrackGeometryImportService
{
    Task<TrackGeometryImportResult> ImportAsync(
        string path,
        TrackGeometryImportCoordinateSpace? csvCoordinateSpace = null,
        CancellationToken ct = default);
}

public interface ITrackGeometryRasterExtractionValidator
{
    TrackGeometryRasterExtractionValidationResult Validate(
        TrackGeometryRasterImportRequest request,
        TrackGeometryImportResult result);
}

public interface ITrackGeometryImportPointSimplifier
{
    IReadOnlyList<TrackGeometryImportPoint> Simplify(
        IReadOnlyList<TrackGeometryImportPoint> points,
        bool isClosedLoop,
        double tolerance,
        int maxPointCount);
}

public interface ITrackLayoutValidator
{
    Task<TrackLayoutValidationResult> ValidateAsync(TrackLayoutDocument document, CancellationToken ct = default);
}

public interface ITrackLayoutNormalizer
{
    TrackLayoutDocument Normalize(TrackLayoutDocument document);
}

public interface ITrackLayoutProjectionService
{
    TrackLayoutProjectionPoint Project(TrackLayoutDocument document, double lapDistanceMeters);
    IReadOnlyList<TrackLayoutProjectionPoint> CreateSampleProjectionPoints(
        TrackLayoutDocument document,
        IReadOnlyList<double>? fractions = null);
}

public interface ITrackLayoutDemandProfileBuilder
{
    TrackDemandProfile Build(TrackLayoutDocument document);
}

public interface ITrackLayoutWorkspaceService
{
    TrackLayoutDocument CreateNew(Track track, string variantSlug, string? variantName = null);
    TrackLayoutDocument Duplicate(TrackLayoutDocument source, string variantSlug, string? variantName = null);
    string GetCanonicalFileName(int trackId, string variantSlug);
    string GetCanonicalFilePath(string layoutDirectory, int trackId, string variantSlug);
    Task<TrackLayoutDocument> OpenAsync(string path, CancellationToken ct = default);
    Task SaveCanonicalAsync(string layoutDirectory, TrackLayoutDocument document, CancellationToken ct = default);
}
