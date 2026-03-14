using GrandPrixTycoon.TrackLayoutTool.Services;

namespace GrandPrixTycoon.Tests.Unit.Tracks.Layouts;

public sealed class RasterImportNotesBuilderTests
{
    [Fact]
    public void Build_AppendsManualCleanupActionsToImportNotes()
    {
        var notes = RasterImportNotesBuilder.Build(
            "Raster-extracted scaffold.",
            "TrackBand",
            "Auto",
            "90 deg",
            0.55d,
            1.2d,
            true,
            true,
            ["Inserted a cleanup point.", "Moved cleanup point 3 in the raster preview."]);

        Assert.Contains("Raster-extracted scaffold.", notes, StringComparison.Ordinal);
        Assert.Contains("Raster import settings: mode=TrackBand", notes, StringComparison.Ordinal);
        Assert.Contains("polarity=Auto", notes, StringComparison.Ordinal);
        Assert.Contains("alphaMask=True", notes, StringComparison.Ordinal);
        Assert.Contains("Review cleanup actions:", notes, StringComparison.Ordinal);
        Assert.Contains("Inserted a cleanup point.", notes, StringComparison.Ordinal);
        Assert.Contains("Moved cleanup point 3", notes, StringComparison.Ordinal);
    }

    [Fact]
    public void Build_IncludesAppliedSmoothingNoteWhenProvided()
    {
        var notes = RasterImportNotesBuilder.Build(
            "Raster-extracted scaffold.",
            "SingleStroke",
            "DarkForeground",
            "0 deg",
            0.45d,
            1d,
            false,
            false,
            ["Applied preview smoothing at strength 0.65."]);

        Assert.Contains("Review cleanup actions:", notes, StringComparison.Ordinal);
        Assert.Contains("Applied preview smoothing at strength 0.65.", notes, StringComparison.Ordinal);
    }
}
