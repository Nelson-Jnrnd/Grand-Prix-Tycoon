namespace GrandPrixTycoon.Infrastructure.Contracts
{
    public interface IContractStore
    {
        Task EnsureInitializedAsync(CancellationToken ct = default);
        Task<Stream> OpenReadAsync(CancellationToken ct = default);
        Task<Stream> OpenWriteAsync(CancellationToken ct = default);
    }
}
