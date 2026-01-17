namespace GrandPrixTycoon.Domain.Management.Countries
{
    public readonly record struct Iso2 : IEquatable<Iso2>
    {
        public string Value { get; init; }
        public Iso2(string value) : this()
        {
            value = (value ?? string.Empty).Trim().ToUpperInvariant();
            if (value.Length != 2)
                throw new ArgumentException("ISO2 must be exactly 2 letters.", nameof(value));
            Value = value;
        }
        public bool Equals(Iso2 other) => Value == other.Value;
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

        public override string ToString() => Value;
    }
}
