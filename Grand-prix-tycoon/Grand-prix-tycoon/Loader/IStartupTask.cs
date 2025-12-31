namespace Grand_prix_tycoon.Loader
{
    public interface IStartupTask
    {
        Task RunAsync(CancellationToken ct = default);
    }
}
