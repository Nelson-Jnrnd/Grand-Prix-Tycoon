using GrandPrixTycoon.Application.Tracks.Layouts;

namespace GrandPrixTycoon.Tests.Unit.Tracks.Layouts;

public sealed class TrackGeometryImportTests
{
    private readonly TrackGeometryImportSerializer _serializer = new();
    private readonly TrackGeometryImportValidator _validator = new();
    private readonly TrackGeometryImportPointSimplifier _simplifier = new();
    private readonly TrackGeometryImportService _service;

    public TrackGeometryImportTests()
    {
        _service = new TrackGeometryImportService(_serializer, _validator);
    }

    [Fact]
    public void Deserialize_ParsesValidScaffoldJson()
    {
        var json = """
        {
          "SchemaVersion": 1,
          "SourceType": "PointList",
          "CoordinateSpace": "Normalized2D",
          "IsClosedLoop": true,
          "LapLengthMeters": 5793.0,
          "StartFinishHint": { "X": 0.512, "Y": 0.083 },
          "SourceName": "Circuit reference map",
          "SourceAttribution": "Internal trace",
          "Notes": "First-pass scaffold",
          "Points": [
            { "Sequence": 1, "X": 0.512, "Y": 0.083 },
            { "Sequence": 2, "X": 0.620, "Y": 0.090 },
            { "Sequence": 3, "X": 0.744, "Y": 0.164 }
          ]
        }
        """;

        var document = _serializer.Deserialize(json);

        Assert.Equal(TrackGeometryImportSourceType.PointList, document.SourceType);
        Assert.Equal(TrackGeometryImportCoordinateSpace.Normalized2D, document.CoordinateSpace);
        Assert.Equal(5793d, document.LapLengthMeters);
        Assert.Equal(3, document.Points.Count);
        Assert.Equal("Circuit reference map", document.SourceName);
    }

    [Fact]
    public async Task ValidateAsync_RejectsMissingRequiredImportFields()
    {
        var document = new TrackGeometryImportDocument
        {
            SchemaVersion = 99,
            CoordinateSpace = TrackGeometryImportCoordinateSpace.Normalized2D,
            Points =
            [
                new TrackGeometryImportPoint { Sequence = 0, X = 2.0, Y = 0.1 }
            ]
        };

        var result = await _validator.ValidateAsync(document);

        Assert.True(result.HasErrors);
        Assert.Contains(result.Issues, x => x.Code == "Import.SchemaVersion");
        Assert.Contains(result.Issues, x => x.Code == "Import.Points.Count");
    }

    [Fact]
    public void Deserialize_RejectsUnknownEnumValue()
    {
        var json = """
        {
          "SchemaVersion": 1,
          "SourceType": "NotReal",
          "CoordinateSpace": "Normalized2D",
          "IsClosedLoop": true,
          "Points": [
            { "Sequence": 1, "X": 0.1, "Y": 0.1 },
            { "Sequence": 2, "X": 0.2, "Y": 0.2 }
          ]
        }
        """;

        var ex = Assert.Throws<InvalidOperationException>(() => _serializer.Deserialize(json));

        Assert.Contains("Invalid track geometry import JSON", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ImportAsync_LoadsImagePixelScaffoldAndPreservesMetadata()
    {
        var tempPath = Path.Combine(Path.GetTempPath(), $"track-import-{Guid.NewGuid():N}.json");
        await File.WriteAllTextAsync(tempPath, """
        {
          "SchemaVersion": 1,
          "SourceType": "VectorFlattened",
          "CoordinateSpace": "ImagePixels",
          "IsClosedLoop": true,
          "LapLengthMeters": 4300.0,
          "StartFinishHint": { "X": 200, "Y": 100 },
          "SourceName": "Vector map",
          "SourceAttribution": "Community trace",
          "Notes": "Import notes",
          "Points": [
            { "Sequence": 1, "X": 100, "Y": 100 },
            { "Sequence": 2, "X": 200, "Y": 100 },
            { "Sequence": 3, "X": 200, "Y": 200 }
          ]
        }
        """);

        try
        {
            var result = await _service.ImportAsync(tempPath);

            Assert.Equal(TrackGeometryImportSourceType.VectorFlattened, result.SourceType);
            Assert.Equal(TrackGeometryImportCoordinateSpace.ImagePixels, result.CoordinateSpace);
            Assert.Equal(4300d, result.LapLengthMeters);
            Assert.Equal("Vector map", result.SourceName);
            Assert.DoesNotContain(result.Issues, x => x.Severity == TrackLayoutIssueSeverity.Error);
        }
        finally
        {
            if (File.Exists(tempPath))
                File.Delete(tempPath);
        }
    }

    [Fact]
    public async Task ImportAsync_ParsesCsvPointListWithoutExplicitSequence()
    {
        var tempPath = Path.Combine(Path.GetTempPath(), $"track-import-{Guid.NewGuid():N}.csv");
        await File.WriteAllTextAsync(tempPath, "x,y\n0.1,0.2\n0.4,0.5\n");

        try
        {
            var result = await _service.ImportAsync(tempPath, TrackGeometryImportCoordinateSpace.Normalized2D);

            Assert.Equal(2, result.Points.Count);
            Assert.Equal(1, result.Points[0].Sequence);
            Assert.Equal(2, result.Points[1].Sequence);
            Assert.Equal(0.4d, result.Points[1].X);
        }
        finally
        {
            if (File.Exists(tempPath))
                File.Delete(tempPath);
        }
    }

    [Fact]
    public async Task ImportAsync_ParsesCsvPointListWithExplicitSequenceAndWhitespace()
    {
        var tempPath = Path.Combine(Path.GetTempPath(), $"track-import-{Guid.NewGuid():N}.csv");
        await File.WriteAllTextAsync(tempPath, "sequence,x,y\n 3 , 10 , 20 \n 4 , 20 , 30 \n");

        try
        {
            var result = await _service.ImportAsync(tempPath, TrackGeometryImportCoordinateSpace.ImagePixels);

            Assert.Equal(3, result.Points[0].Sequence);
            Assert.Equal(20d, result.Points[1].X);
            Assert.Equal(TrackGeometryImportCoordinateSpace.ImagePixels, result.CoordinateSpace);
        }
        finally
        {
            if (File.Exists(tempPath))
                File.Delete(tempPath);
        }
    }

    [Fact]
    public async Task ImportAsync_RejectsInvalidCsvNumbers()
    {
        var tempPath = Path.Combine(Path.GetTempPath(), $"track-import-{Guid.NewGuid():N}.csv");
        await File.WriteAllTextAsync(tempPath, "x,y\n0.1,nope\n");

        try
        {
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                _service.ImportAsync(tempPath, TrackGeometryImportCoordinateSpace.Normalized2D));

            Assert.Contains("not a valid numeric row", ex.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            if (File.Exists(tempPath))
                File.Delete(tempPath);
        }
    }

    [Fact]
    public void Simplify_ClosedLoopKeepsMinimumSafetyFloor()
    {
        var points = Enumerable.Range(0, 40)
            .Select(index => new TrackGeometryImportPoint
            {
                Sequence = index + 1,
                X = index,
                Y = index % 2 == 0 ? 0d : 0.1d
            })
            .ToList();
        points.Add(points[0] with { Sequence = points.Count + 1 });

        var simplified = _simplifier.Simplify(points, isClosedLoop: true, tolerance: 5d, maxPointCount: 240);

        Assert.True(simplified.Count >= TrackGeometryImportPointSimplifier.MinimumClosedLoopPointFloor);
        Assert.Equal(simplified[0].X, simplified[^1].X, 6);
        Assert.Equal(simplified[0].Y, simplified[^1].Y, 6);
    }
}
