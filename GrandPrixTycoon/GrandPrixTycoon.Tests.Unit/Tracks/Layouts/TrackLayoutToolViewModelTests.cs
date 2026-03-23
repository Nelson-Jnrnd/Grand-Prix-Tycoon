using GrandPrixTycoon.Application.Tracks;
using GrandPrixTycoon.Application.Tracks.Layouts;
using GrandPrixTycoon.Domain.Racing;
using GrandPrixTycoon.TrackLayoutTool.Infrastructure;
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
            var uiDispatcher = new RecordingUiDispatcher();

            var viewModel = new MainWindowViewModel(
                uiDispatcher,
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
            Assert.All(preview.Document.Geometry.Points, point =>
            {
                Assert.InRange(point.X, 0d, 1d);
                Assert.InRange(point.Y, 0d, 1d);
            });
            Assert.NotNull(preview.Document.AuthoringMetadata);
            Assert.Contains("VectorFlattened", preview.Document.AuthoringMetadata!.Source!, StringComparison.Ordinal);
            Assert.Contains("Reference Map", preview.Document.AuthoringMetadata.Source!, StringComparison.Ordinal);
            Assert.Contains("Imported for test coverage.", preview.Document.AuthoringMetadata.Notes!, StringComparison.Ordinal);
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
            var uiDispatcher = new RecordingUiDispatcher();

            var viewModel = new MainWindowViewModel(
                uiDispatcher,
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

            Assert.NotNull(preview.Document.AuthoringMetadata);
            Assert.Contains("RasterExtracted", preview.Document.AuthoringMetadata!.Source!, StringComparison.Ordinal);
            Assert.Contains("Synthetic Raster", preview.Document.AuthoringMetadata.Source!, StringComparison.Ordinal);
            Assert.Contains("Raster import settings", preview.Document.AuthoringMetadata.Notes!, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public async Task ImportGeometry_PreservesClosedRasterCandidateAfterRepair()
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
            var uiDispatcher = new RecordingUiDispatcher();

            var viewModel = new MainWindowViewModel(
                uiDispatcher,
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
                RasterDiagnostics = new TrackGeometryRasterExtractionDiagnostics
                {
                    GapAutoBridged = true,
                    GapBridgeDistance = 2d
                },
                SourceName = "Repaired Raster",
                Notes = "Loop repaired during raster extraction.",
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

            Assert.True(preview.Document.Geometry.IsClosedLoop);
            Assert.Equal(preview.Document.Geometry.Points[0].X, preview.Document.Geometry.Points[^1].X, 6);
            Assert.Equal(preview.Document.Geometry.Points[0].Y, preview.Document.Geometry.Points[^1].Y, 6);
            Assert.Contains("Repaired Raster", preview.Document.AuthoringMetadata!.Source!, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public async Task ImportGeometry_PreservesOpenScaffoldThroughPreviewAndBlocksCanonicalSave()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "gpt-track-layout-vm-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);

        try
        {
            var viewModel = await CreateViewModelAsync(tempRoot);

            viewModel.ImportGeometry(new TrackGeometryImportResult
            {
                SourceType = TrackGeometryImportSourceType.RasterExtracted,
                CoordinateSpace = TrackGeometryImportCoordinateSpace.ImagePixels,
                IsClosedLoop = false,
                SourceName = "Open Raster",
                Notes = "Accepted as an open scaffold.",
                Points =
                [
                    new TrackGeometryImportPoint { Sequence = 1, X = 10d, Y = 10d },
                    new TrackGeometryImportPoint { Sequence = 2, X = 40d, Y = 10d },
                    new TrackGeometryImportPoint { Sequence = 3, X = 55d, Y = 30d },
                    new TrackGeometryImportPoint { Sequence = 4, X = 40d, Y = 50d }
                ]
            });

            var preview = await viewModel.RefreshPreviewAsync();
            var saved = await viewModel.SaveAsync();

            Assert.False(viewModel.IsGeometryClosedLoop);
            Assert.False(preview.Document.Geometry.IsClosedLoop);
            Assert.False(saved);
            Assert.Contains(viewModel.Issues, x => x.Code == "Geometry.OpenScaffold.SaveBlocked");
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public async Task SaveAsync_BlocksCanonicalSaveForSelfCrossingGeometry()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "gpt-track-layout-vm-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);

        try
        {
            var viewModel = await CreateViewModelAsync(tempRoot);

            viewModel.ImportGeometry(new TrackGeometryImportResult
            {
                SourceType = TrackGeometryImportSourceType.VectorFlattened,
                CoordinateSpace = TrackGeometryImportCoordinateSpace.ImagePixels,
                IsClosedLoop = true,
                SourceName = "Crossing Fixture",
                Points =
                [
                    new TrackGeometryImportPoint { Sequence = 1, X = 10d, Y = 10d },
                    new TrackGeometryImportPoint { Sequence = 2, X = 50d, Y = 50d },
                    new TrackGeometryImportPoint { Sequence = 3, X = 10d, Y = 50d },
                    new TrackGeometryImportPoint { Sequence = 4, X = 50d, Y = 10d },
                    new TrackGeometryImportPoint { Sequence = 5, X = 10d, Y = 10d }
                ]
            });

            var preview = await viewModel.RefreshPreviewAsync();
            var saved = await viewModel.SaveAsync();

            Assert.Contains(viewModel.Issues, x => x.Code == "Geometry.SelfCrossing");
            Assert.Contains(viewModel.Issues, x => x.Code == "Geometry.SelfCrossing.SaveBlocked");
            Assert.True(preview.Document.Geometry.IsClosedLoop);
            Assert.False(saved);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public async Task AddPoint_AppendsToEndWhenNoPointHasBeenExplicitlySelected()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "gpt-track-layout-vm-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);

        try
        {
            var viewModel = await CreateViewModelAsync(tempRoot);
            viewModel.ImportGeometry(new TrackGeometryImportResult
            {
                SourceType = TrackGeometryImportSourceType.VectorFlattened,
                CoordinateSpace = TrackGeometryImportCoordinateSpace.ImagePixels,
                IsClosedLoop = false,
                Points =
                [
                    new TrackGeometryImportPoint { Sequence = 1, X = 10d, Y = 10d },
                    new TrackGeometryImportPoint { Sequence = 2, X = 30d, Y = 10d },
                    new TrackGeometryImportPoint { Sequence = 3, X = 30d, Y = 30d }
                ]
            });

            Assert.Null(viewModel.SelectedPoint);

            viewModel.AddPoint(0.9d, 0.8d);

            Assert.Equal(4, viewModel.Points.Count);
            Assert.Equal(4, viewModel.Points[^1].Sequence);
            Assert.Equal(0.9d, viewModel.Points[^1].X);
            Assert.Equal(0.8d, viewModel.Points[^1].Y);
            Assert.Same(viewModel.Points[^1], viewModel.SelectedPoint);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public async Task AddPoint_InsertsAfterCurrentlySelectedPoint()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "gpt-track-layout-vm-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);

        try
        {
            var viewModel = await CreateViewModelAsync(tempRoot);
            viewModel.ImportGeometry(new TrackGeometryImportResult
            {
                SourceType = TrackGeometryImportSourceType.VectorFlattened,
                CoordinateSpace = TrackGeometryImportCoordinateSpace.ImagePixels,
                IsClosedLoop = false,
                Points =
                [
                    new TrackGeometryImportPoint { Sequence = 1, X = 10d, Y = 10d },
                    new TrackGeometryImportPoint { Sequence = 2, X = 30d, Y = 10d },
                    new TrackGeometryImportPoint { Sequence = 3, X = 30d, Y = 30d }
                ]
            });

            viewModel.SelectedPoint = viewModel.Points[1];

            viewModel.AddPoint(0.4d, 0.6d);

            Assert.Equal(4, viewModel.Points.Count);
            Assert.Equal(1, viewModel.Points[0].Sequence);
            Assert.Equal(2, viewModel.Points[1].Sequence);
            Assert.Equal(3, viewModel.Points[2].Sequence);
            Assert.Equal(4, viewModel.Points[3].Sequence);
            Assert.Equal(0.4d, viewModel.Points[2].X);
            Assert.Equal(0.6d, viewModel.Points[2].Y);
            Assert.Same(viewModel.Points[2], viewModel.SelectedPoint);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public async Task InitializeAsync_UsesDispatcherForTrackPopulation()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "gpt-track-layout-vm-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);

        try
        {
            var uiDispatcher = new RecordingUiDispatcher();
            var viewModel = CreateViewModel(tempRoot, uiDispatcher, new AsyncTrackCatalog(), new TrackLayoutValidator(new AsyncTrackCatalog()));

            await viewModel.InitializeAsync();

            Assert.True(uiDispatcher.InvocationCount > 0);
            Assert.NotEmpty(viewModel.Tracks);
            Assert.NotNull(viewModel.SelectedTrack);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public async Task OpenAsync_UsesDispatcherForLoadedDocumentApplication()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "gpt-track-layout-vm-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);

        try
        {
            var document = TrackLayoutTestData.CreateValidDocument();
            var path = Path.Combine(tempRoot, "7-main-layout.json");
            var serializer = new TrackLayoutSerializer();
            await serializer.SaveAsync(path, document);

            var uiDispatcher = new RecordingUiDispatcher();
            var trackCatalog = new AsyncTrackCatalog();
            var validator = new TrackLayoutValidator(trackCatalog);
            var viewModel = CreateViewModel(tempRoot, uiDispatcher, trackCatalog, validator, serializer);

            await viewModel.InitializeAsync();
            var beforeOpenInvocations = uiDispatcher.InvocationCount;

            await viewModel.OpenAsync(path);

            Assert.True(uiDispatcher.InvocationCount > beforeOpenInvocations);
            Assert.Equal(path, viewModel.CurrentFilePath);
            Assert.Equal(document.TrackName, viewModel.TrackName);
            Assert.Equal(document.VariantSlug, viewModel.VariantSlug);
            Assert.Equal(document.Geometry.Points.Count, viewModel.Points.Count);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }

    [Fact]
    public async Task RefreshPreviewAsync_UsesDispatcherForPreviewCollections()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "gpt-track-layout-vm-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);

        try
        {
            var uiDispatcher = new RecordingUiDispatcher();
            var trackCatalog = new AsyncTrackCatalog();
            var validator = new DelayedTrackLayoutValidator(trackCatalog);
            var viewModel = CreateViewModel(tempRoot, uiDispatcher, trackCatalog, validator);

            await viewModel.InitializeAsync();
            var beforeRefreshInvocations = uiDispatcher.InvocationCount;

            var preview = await viewModel.RefreshPreviewAsync();

            Assert.True(uiDispatcher.InvocationCount > beforeRefreshInvocations);
            Assert.Same(preview.Document, viewModel.PreviewDocument);
            Assert.NotEmpty(viewModel.Issues);
            Assert.NotEmpty(viewModel.DemandSummaries);
            Assert.NotEmpty(viewModel.ProjectionSamples);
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

    private sealed class AsyncTrackCatalog : ITrackCatalog
    {
        private static readonly Track TestTrack = new(7, "Test Circuit", "UK", "Towcester");

        public async Task<IReadOnlyList<Track>> GetAllAsync(CancellationToken ct = default)
        {
            await Task.Yield();
            return [TestTrack];
        }

        public async Task<Track?> FindByIdAsync(int id, CancellationToken ct = default)
        {
            await Task.Yield();
            return id == TestTrack.Id ? TestTrack : null;
        }
    }

    private sealed class DelayedTrackLayoutValidator : ITrackLayoutValidator
    {
        private readonly TrackLayoutValidator _inner;

        public DelayedTrackLayoutValidator(ITrackCatalog trackCatalog)
        {
            _inner = new TrackLayoutValidator(trackCatalog);
        }

        public async Task<TrackLayoutValidationResult> ValidateAsync(TrackLayoutDocument document, CancellationToken ct = default)
        {
            await Task.Yield();
            return await _inner.ValidateAsync(document, ct);
        }
    }

    private sealed class RecordingUiDispatcher : IUiDispatcher
    {
        public int InvocationCount { get; private set; }

        public Task InvokeAsync(Action action, CancellationToken ct = default)
        {
            InvocationCount++;
            ct.ThrowIfCancellationRequested();
            action();
            return Task.CompletedTask;
        }

        public Task<T> InvokeAsync<T>(Func<T> action, CancellationToken ct = default)
        {
            InvocationCount++;
            ct.ThrowIfCancellationRequested();
            return Task.FromResult(action());
        }
    }

    private static async Task<MainWindowViewModel> CreateViewModelAsync(string tempRoot)
    {
        var viewModel = CreateViewModel(tempRoot, new RecordingUiDispatcher(), new StubTrackCatalog(), new TrackLayoutValidator(new StubTrackCatalog()));

        await viewModel.InitializeAsync();
        return viewModel;
    }

    private static MainWindowViewModel CreateViewModel(
        string tempRoot,
        IUiDispatcher uiDispatcher,
        ITrackCatalog trackCatalog,
        ITrackLayoutValidator validator,
        ITrackLayoutSerializer? serializer = null)
    {
        serializer ??= new TrackLayoutSerializer();

        var workspacePaths = new WorkspacePaths(tempRoot, "ignored.sqlite", tempRoot);
        var normalizer = new TrackLayoutNormalizer();
        var projection = new TrackLayoutProjectionService();
        var demandBuilder = new TrackLayoutDemandProfileBuilder();
        var workspaceService = new TrackLayoutWorkspaceService(serializer);

        return new MainWindowViewModel(
            uiDispatcher,
            workspacePaths,
            trackCatalog,
            serializer,
            validator,
            normalizer,
            projection,
            demandBuilder,
            workspaceService);
    }
}
