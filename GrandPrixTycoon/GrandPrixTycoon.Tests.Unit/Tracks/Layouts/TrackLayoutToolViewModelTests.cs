using GrandPrixTycoon.Application.Tracks;
using GrandPrixTycoon.Application.Tracks.Layouts;
using GrandPrixTycoon.Domain.Racing;
using GrandPrixTycoon.TrackLayoutTool.Services;
using GrandPrixTycoon.TrackLayoutTool.ViewModels;

namespace GrandPrixTycoon.Tests.Unit.Tracks.Layouts;

public sealed class TrackLayoutToolViewModelTests
{
    [Fact]
    public async Task ImportGeometry_AppliesLapLengthStartFinishHintAndProvenance()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "gpt-track-layout-vm-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);

        try
        {
            var workspacePaths = new WorkspacePaths(tempRoot, "ignored.sqlite", tempRoot);
            var trackCatalog = new StubTrackCatalog();
            var serializer = new TrackLayoutSerializer();
            var validator = new TrackLayoutValidator(trackCatalog);
            var normalizer = new TrackLayoutNormalizer();
            var projection = new TrackLayoutProjectionService();
            var demandBuilder = new TrackLayoutDemandProfileBuilder();
            var workspaceService = new TrackLayoutWorkspaceService(serializer);

            var viewModel = new MainWindowViewModel(
                workspacePaths,
                trackCatalog,
                serializer,
                validator,
                normalizer,
                projection,
                demandBuilder,
                workspaceService);

            await viewModel.InitializeAsync();

            viewModel.ImportGeometry(new TrackGeometryImportResult
            {
                SourceType = TrackGeometryImportSourceType.VectorFlattened,
                CoordinateSpace = TrackGeometryImportCoordinateSpace.ImagePixels,
                LapLengthMeters = 4000d,
                StartFinishHint = new TrackGeometryImportStartFinishHint { X = 300d, Y = 100d },
                SourceName = "Reference Map",
                SourceAttribution = "Internal trace",
                Notes = "Imported for test coverage.",
                Points =
                [
                    new TrackGeometryImportPoint { Sequence = 1, X = 100d, Y = 100d },
                    new TrackGeometryImportPoint { Sequence = 2, X = 300d, Y = 100d },
                    new TrackGeometryImportPoint { Sequence = 3, X = 300d, Y = 300d },
                    new TrackGeometryImportPoint { Sequence = 4, X = 100d, Y = 300d },
                    new TrackGeometryImportPoint { Sequence = 5, X = 100d, Y = 100d }
                ]
            });

            var preview = await viewModel.RefreshPreviewAsync();

            Assert.Equal(4000d, viewModel.LapLengthMeters);
            Assert.InRange(viewModel.StartFinishDistanceMeters, 950d, 1050d);
            Assert.All(preview.Geometry.Points, point =>
            {
                Assert.InRange(point.X, 0d, 1d);
                Assert.InRange(point.Y, 0d, 1d);
            });
            Assert.NotNull(preview.AuthoringMetadata);
            Assert.Contains("VectorFlattened", preview.AuthoringMetadata!.Source!, StringComparison.Ordinal);
            Assert.Contains("Reference Map", preview.AuthoringMetadata.Source!, StringComparison.Ordinal);
            Assert.Contains("Imported for test coverage.", preview.AuthoringMetadata.Notes!, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public async Task ImportGeometry_PreservesRasterExtractedProvenance()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "gpt-track-layout-vm-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);

        try
        {
            var workspacePaths = new WorkspacePaths(tempRoot, "ignored.sqlite", tempRoot);
            var trackCatalog = new StubTrackCatalog();
            var serializer = new TrackLayoutSerializer();
            var validator = new TrackLayoutValidator(trackCatalog);
            var normalizer = new TrackLayoutNormalizer();
            var projection = new TrackLayoutProjectionService();
            var demandBuilder = new TrackLayoutDemandProfileBuilder();
            var workspaceService = new TrackLayoutWorkspaceService(serializer);

            var viewModel = new MainWindowViewModel(
                workspacePaths,
                trackCatalog,
                serializer,
                validator,
                normalizer,
                projection,
                demandBuilder,
                workspaceService);

            await viewModel.InitializeAsync();

            viewModel.ImportGeometry(new TrackGeometryImportResult
            {
                SourceType = TrackGeometryImportSourceType.RasterExtracted,
                CoordinateSpace = TrackGeometryImportCoordinateSpace.ImagePixels,
                IsClosedLoop = true,
                SourceName = "Synthetic Raster",
                SourceAttribution = "Unit Test Fixture",
                Notes = "Raster import settings: mode=TrackBand.",
                Points =
                [
                    new TrackGeometryImportPoint { Sequence = 1, X = 10d, Y = 10d },
                    new TrackGeometryImportPoint { Sequence = 2, X = 30d, Y = 10d },
                    new TrackGeometryImportPoint { Sequence = 3, X = 30d, Y = 30d },
                    new TrackGeometryImportPoint { Sequence = 4, X = 10d, Y = 30d },
                    new TrackGeometryImportPoint { Sequence = 5, X = 10d, Y = 10d }
                ]
            });

            var preview = await viewModel.RefreshPreviewAsync();

            Assert.NotNull(preview.AuthoringMetadata);
            Assert.Contains("RasterExtracted", preview.AuthoringMetadata!.Source!, StringComparison.Ordinal);
            Assert.Contains("Synthetic Raster", preview.AuthoringMetadata.Source!, StringComparison.Ordinal);
            Assert.Contains("Raster import settings", preview.AuthoringMetadata.Notes!, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    private sealed class StubTrackCatalog : ITrackCatalog
    {
        private static readonly Track TestTrack = new(7, "Test Circuit", "UK", "Towcester");

        public Task<IReadOnlyList<Track>> GetAllAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Track>>([TestTrack]);

        public Task<Track?> FindByIdAsync(int id, CancellationToken ct = default) =>
            Task.FromResult<Track?>(id == TestTrack.Id ? TestTrack : null);
    }
}
