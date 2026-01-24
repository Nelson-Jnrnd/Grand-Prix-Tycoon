namespace GrandPrixTycoon.Infrastructure.Teams
{
    public interface ITeamJsonSource
    {
        Task<Stream> OpenAsync(CancellationToken ct = default);
    }
}
