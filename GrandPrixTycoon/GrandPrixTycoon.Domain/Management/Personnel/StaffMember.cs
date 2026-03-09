using GrandPrixTycoon.Domain.Management.Countries;

namespace GrandPrixTycoon.Domain.Management.Personnel;

public sealed class StaffMember
{
    public StaffMember(
        Guid id,
        string firstName,
        string lastName,
        DateOnly dateOfBirth,
        Iso2 nationality,
        Gender gender,
        StaffRole role,
        SkillSet skills)
    {
        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        FirstName = firstName ?? throw new ArgumentNullException(nameof(firstName));
        LastName = lastName ?? throw new ArgumentNullException(nameof(lastName));
        DateOfBirth = dateOfBirth;
        Nationality = nationality;
        Gender = gender;
        Role = role;
        Skills = skills ?? throw new ArgumentNullException(nameof(skills));
    }

    public Guid Id { get; }
    public string FirstName { get; }
    public string LastName { get; }
    public string FullName => $"{FirstName} {LastName}";
    public DateOnly DateOfBirth { get; }
    public Iso2 Nationality { get; }
    public Gender Gender { get; }
    public StaffRole Role { get; }
    public SkillSet Skills { get; }
}
