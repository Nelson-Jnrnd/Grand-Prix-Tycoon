using GPT_Core.management.personnel;

namespace Grand_prix_tycoon.Components.Pages
{
    public partial class Persons
    {
        private readonly List<Person> _persons = new()
        {
            new Person("Lewis", "Hamilton", new DateOnly(1985, 1, 7), "UK", Gender.Male),
            new Person("Sebastian", "Vettel", new DateOnly(1987, 7, 1), "DE", Gender.Male),
        };
    }
}