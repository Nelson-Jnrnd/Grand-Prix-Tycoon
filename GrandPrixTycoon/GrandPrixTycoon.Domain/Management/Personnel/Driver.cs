using GrandPrixTycoon.Domain.Management.Countries;

namespace GrandPrixTycoon.Domain.Management.Personnel
{
    public class Driver : Person
    {
        public Driver(
            long pageId,
            string firstName,
            string lastName,
            DateOnly dateOfBirth,
            Iso2 nationality,
            Gender gender,
            string? carNumber)
            : base(pageId, firstName, lastName, dateOfBirth, nationality, gender)
        {
            CarNumber = carNumber;
        }

        public string? CarNumber { get; }
    }
}
