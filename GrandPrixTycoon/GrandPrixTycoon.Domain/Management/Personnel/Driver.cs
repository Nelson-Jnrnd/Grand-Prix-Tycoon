using GrandPrixTycoon.Domain.Management.Countries;

namespace GrandPrixTycoon.Domain.Management.Personnel
{
    public class Driver : Person
    {
        public Driver(
            Guid id,
            string firstName,
            string lastName,
            DateOnly dateOfBirth,
            Iso2 nationality,
            Gender gender,
            string? carNumber)
            : base(id, firstName, lastName, dateOfBirth, nationality, gender)
        {
            CarNumber = carNumber;
        }

        public Driver(
            string firstName,
            string lastName,
            DateOnly dateOfBirth,
            Iso2 nationality,
            Gender gender,
            string? carNumber)
            : base(firstName, lastName, dateOfBirth, nationality, gender)
        {
            CarNumber = carNumber;
        }

        public string? CarNumber { get; }
    }
}
