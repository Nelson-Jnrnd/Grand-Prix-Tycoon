using GrandPrixTycoon.Application.Tracks.Layouts;
using GrandPrixTycoon.Domain.Racing;

namespace GrandPrixTycoon.Tests.Integration.Tracks.Layouts;

public sealed class TrackLayoutWorkspaceServiceTests
{
    [Fact]
    public async Task WorkspaceFlow_CreatesSavesReopensAndDuplicatesDeterministically()
    {
        var serializer = new TrackLayoutSerializer();
        var workspace = new TrackLayoutWorkspaceService(serializer);
        var track = new Track(19, "Integration Circuit", "US", "Austin");
        var tempRoot = Path.Combine(Path.GetTempPath(), "gpt-track-layout-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);

        try
        {
            var created = workspace.CreateNew(track, "main-layout", "Main Layout") with
            {
                LapLengthMeters = 5300
            };

            await workspace.SaveCanonicalAsync(tempRoot, created);
            var canonicalPath = workspace.GetCanonicalFilePath(tempRoot, 19, "main-layout");
            Assert.True(File.Exists(canonicalPath));

            var reopened = await workspace.OpenAsync(canonicalPath);
            Assert.Equal("19-main-layout", reopened.LayoutId);

            var duplicate = workspace.Duplicate(reopened, "short-layout", "Short Layout");
            await workspace.SaveCanonicalAsync(tempRoot, duplicate);

            var duplicatePath = workspace.GetCanonicalFilePath(tempRoot, 19, "short-layout");
            Assert.True(File.Exists(duplicatePath));
            Assert.Equal("19-short-layout.json", Path.GetFileName(duplicatePath));

            var duplicateJson = await File.ReadAllTextAsync(duplicatePath);
            Assert.Contains("\"LayoutId\": \"19-short-layout\"", duplicateJson, StringComparison.Ordinal);
            Assert.Contains("\"VariantName\": \"Short Layout\"", duplicateJson, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }
}
