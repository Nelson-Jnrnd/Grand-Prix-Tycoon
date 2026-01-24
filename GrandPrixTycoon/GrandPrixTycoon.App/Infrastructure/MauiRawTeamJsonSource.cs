using GrandPrixTycoon.Infrastructure.Teams;

namespace GrandPrixTycoon.App.Infrastructure
{
    internal sealed class MauiRawTeamJsonSource : ITeamJsonSource
    {
        private readonly string _relativePath;

        public MauiRawTeamJsonSource(string relativePath)
        {
            _relativePath = relativePath;
        }

        public async Task<Stream> OpenAsync(CancellationToken ct = default)
        {
            return await FileSystem.OpenAppPackageFileAsync(_relativePath);
        }
    }
}
