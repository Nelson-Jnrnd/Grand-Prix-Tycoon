namespace GrandPrixTycoon.Domain.Management.Car;

/// <summary>
/// A specific version of a car part. Each part contributes attribute values
/// weighted by PartAttributeMapping. Newer versions replace the old ones in
/// the active car profile; old versions are preserved as history.
/// </summary>
public sealed class PartSpec
{
    public PartSpec(
        Guid id,
        int teamId,
        PartCategory category,
        int version,
        string name,
        IReadOnlyDictionary<CarAttribute, int> attributeContributions,
        int reliabilityRating,
        DateOnly introducedDate,
        Guid? originProjectId = null)
    {
        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        TeamId = teamId;
        Category = category;
        Version = version;
        Name = name ?? throw new ArgumentNullException(nameof(name));
        AttributeContributions = attributeContributions
            ?? throw new ArgumentNullException(nameof(attributeContributions));
        ReliabilityRating = Math.Clamp(reliabilityRating, 1, 99);
        IntroducedDate = introducedDate;
        OriginProjectId = originProjectId;
    }

    public Guid Id { get; }
    public int TeamId { get; }
    public PartCategory Category { get; }
    public int Version { get; }
    public string Name { get; }
    public IReadOnlyDictionary<CarAttribute, int> AttributeContributions { get; }
    public int ReliabilityRating { get; }
    public DateOnly IntroducedDate { get; }
    public Guid? OriginProjectId { get; }

    public int OverallContribution =>
        AttributeContributions.Count > 0
            ? (int)AttributeContributions.Values.Average()
            : 0;
}
