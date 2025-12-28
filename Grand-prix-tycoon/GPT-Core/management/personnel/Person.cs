namespace GPT_Core.management.personnel
{
    public class Person(string firstName, string lastName, DateOnly dateOfBirth, string countryCode, Gender gender)
    {
        public string FirstName { get; } = firstName;
        public string LastName { get; } = lastName;
        public DateOnly DateOfBirth { get; } = dateOfBirth;
        public Country Nationality { get; } = CountryRegistry.Get(countryCode);
        public Gender Gender { get; } = gender;
    }
}
