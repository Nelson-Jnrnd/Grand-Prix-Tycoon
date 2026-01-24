namespace GrandPrixTycoon.Domain.Management.Contracts
{
    public abstract class Condition
    {
        public Guid Id { get; } = Guid.NewGuid();
    }
}
