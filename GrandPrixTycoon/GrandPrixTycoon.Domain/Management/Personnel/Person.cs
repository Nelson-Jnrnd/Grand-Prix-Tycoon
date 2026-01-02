using GrandPrixTycoon.Domain.Management.Countries;

namespace GrandPrixTycoon.Domain.Management.Personnel
{
    public class Person(string firstName, string lastName, DateOnly dateOfBirth, Country nationality, Gender gender)
    {
        public string FirstName { get; } = firstName;
        public string LastName { get; } = lastName;
        public DateOnly DateOfBirth { get; } = dateOfBirth;
        public Country Nationality { get; } = nationality;
        public Gender Gender { get; } = gender;
        // TODO : Implement age calculation based on game time
        public int Age => DateTime.Today.Year - DateOfBirth.Year - (DateTime.Today.DayOfYear < DateOfBirth.DayOfYear ? 1 : 0);
    }
}
