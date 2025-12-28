namespace GPT_Core.management.personnel
{
    public class Person(string firstName, string lastName, DateOnly dateOfBirth, Country country, Gender gender)
    {
        public string FirstName { get; } = firstName;
        public string LastName { get; } = lastName;
        public DateOnly DateOfBirth { get; } = dateOfBirth;
        public Country Country { get; } = country;
        public Gender Gender { get; } = gender;
    }
}
