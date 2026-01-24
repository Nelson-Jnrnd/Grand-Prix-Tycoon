namespace GrandPrixTycoon.Domain.Management.Teams
{
    public readonly record struct TeamCode : IEquatable<TeamCode>
    {
        public string Value { get; init; }

        public TeamCode(string value) : this()
        {
            value = (value ?? string.Empty).Trim().ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("Team code must be provided.", nameof(value));

            Value = value;
        }

        public bool Equals(TeamCode other) => Value == other.Value;
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);
        public override string ToString() => Value;
    }
}
