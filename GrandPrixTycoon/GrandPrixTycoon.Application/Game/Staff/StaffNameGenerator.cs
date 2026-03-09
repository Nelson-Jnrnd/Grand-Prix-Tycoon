using GrandPrixTycoon.Domain.Management.Countries;
using GrandPrixTycoon.Domain.Management.Personnel;

namespace GrandPrixTycoon.Application.Game.Staff;

public sealed class StaffNameGenerator
{
    private static readonly (string[] FirstMale, string[] FirstFemale, string[] Last, string[] Nationalities)[] NamePools =
    [
        // British / Irish
        (
            ["James", "William", "Oliver", "George", "Thomas", "Harry", "Jack", "Charlie", "Daniel", "Matthew", "Andrew", "Richard", "Simon", "Patrick", "Mark"],
            ["Charlotte", "Emily", "Sophie", "Jessica", "Hannah", "Olivia", "Lucy", "Sarah", "Emma", "Laura", "Kate", "Rebecca", "Rachel", "Claire", "Victoria"],
            ["Smith", "Jones", "Williams", "Taylor", "Brown", "Davies", "Evans", "Wilson", "Thomas", "Roberts", "Walker", "Wright", "Thompson", "Hall", "Clarke", "Mitchell", "Phillips", "Campbell", "Parker", "Collins"],
            ["GB", "IE"]
        ),
        // Italian
        (
            ["Marco", "Luca", "Alessandro", "Matteo", "Andrea", "Giuseppe", "Lorenzo", "Francesco", "Davide", "Stefano", "Roberto", "Paolo", "Simone", "Fabio", "Gianluca"],
            ["Giulia", "Sara", "Valentina", "Chiara", "Francesca", "Alessia", "Laura", "Martina", "Elena", "Silvia"],
            ["Rossi", "Russo", "Ferrari", "Esposito", "Bianchi", "Romano", "Colombo", "Ricci", "Marino", "Greco", "Bruno", "Galli", "Conti", "Costa", "Moretti", "Barbieri", "Fontana", "Rinaldi"],
            ["IT"]
        ),
        // German / Austrian / Swiss-German
        (
            ["Maximilian", "Felix", "Lukas", "Jonas", "Paul", "Leon", "Tim", "Niklas", "Moritz", "Jan", "Stefan", "Tobias", "Michael", "Florian", "Christoph"],
            ["Anna", "Lena", "Marie", "Katharina", "Julia", "Lisa", "Laura", "Sarah", "Johanna", "Sophia"],
            ["Muller", "Schmidt", "Schneider", "Fischer", "Weber", "Meyer", "Wagner", "Becker", "Schulz", "Hoffmann", "Koch", "Richter", "Wolf", "Braun", "Hartmann", "Krause", "Werner"],
            ["DE", "AT", "CH"]
        ),
        // French / Belgian / Swiss-French
        (
            ["Lucas", "Hugo", "Gabriel", "Louis", "Jules", "Antoine", "Pierre", "Mathieu", "Nicolas", "Alexandre", "Julien", "Thomas", "Clement", "Romain", "Baptiste"],
            ["Camille", "Emma", "Lea", "Chloe", "Louise", "Manon", "Claire", "Marie", "Julie", "Sophie"],
            ["Martin", "Bernard", "Dubois", "Thomas", "Robert", "Richard", "Petit", "Durand", "Leroy", "Moreau", "Simon", "Laurent", "Lefebvre", "Michel", "Garcia", "Fournier", "Mercier"],
            ["FR", "BE"]
        ),
        // Spanish / Latin American
        (
            ["Carlos", "Miguel", "Alejandro", "Javier", "Pablo", "Daniel", "Fernando", "Antonio", "Luis", "Diego", "Sergio", "Raul", "Jorge", "Enrique", "Manuel"],
            ["Maria", "Elena", "Carmen", "Ana", "Isabel", "Laura", "Lucia", "Paula", "Marta", "Sofia"],
            ["Garcia", "Martinez", "Lopez", "Hernandez", "Gonzalez", "Rodriguez", "Sanchez", "Ramirez", "Torres", "Flores", "Rivera", "Gomez", "Diaz", "Cruz", "Morales", "Reyes", "Ortiz"],
            ["ES", "MX", "AR", "BR", "CO"]
        ),
        // Japanese
        (
            ["Takeshi", "Hiroshi", "Kenji", "Yuki", "Akira", "Ryo", "Naoki", "Koji", "Shinji", "Daiki"],
            ["Yuki", "Sakura", "Haruka", "Aoi", "Rina", "Mai", "Mika", "Emi", "Kana", "Yui"],
            ["Tanaka", "Suzuki", "Takahashi", "Watanabe", "Ito", "Yamamoto", "Nakamura", "Kobayashi", "Kato", "Yoshida", "Yamada", "Sasaki", "Matsumoto", "Inoue", "Kimura"],
            ["JP"]
        ),
        // American / Canadian
        (
            ["Michael", "Christopher", "David", "John", "Robert", "Brian", "Kevin", "Steven", "Jason", "Ryan", "Brandon", "Tyler", "Justin", "Kyle", "Nathan"],
            ["Jennifer", "Amanda", "Jessica", "Ashley", "Sarah", "Stephanie", "Nicole", "Lauren", "Megan", "Rachel"],
            ["Johnson", "Williams", "Brown", "Jones", "Davis", "Miller", "Wilson", "Moore", "Anderson", "Jackson", "Harris", "Martin", "Thompson", "White", "Lewis", "Clark", "Robinson", "Young"],
            ["US", "CA"]
        ),
        // Indian
        (
            ["Rahul", "Arjun", "Vikram", "Aditya", "Rohan", "Karthik", "Aarav", "Vivek", "Pradeep", "Sanjay"],
            ["Priya", "Ananya", "Neha", "Kavya", "Shruti", "Aisha", "Meera", "Divya", "Pooja", "Nisha"],
            ["Patel", "Sharma", "Singh", "Kumar", "Gupta", "Agarwal", "Mehta", "Reddy", "Rao", "Joshi", "Nair", "Iyer", "Desai", "Shah", "Mishra"],
            ["IN"]
        ),
    ];

    public (string FirstName, string LastName, Iso2 Nationality, Gender Gender) Generate(Random rng)
    {
        var pool = NamePools[rng.Next(NamePools.Length)];
        var gender = rng.Next(100) < 75 ? Gender.Male : Gender.Female;
        var firstName = gender == Gender.Male
            ? pool.FirstMale[rng.Next(pool.FirstMale.Length)]
            : pool.FirstFemale[rng.Next(pool.FirstFemale.Length)];
        var lastName = pool.Last[rng.Next(pool.Last.Length)];
        var nationality = new Iso2(pool.Nationalities[rng.Next(pool.Nationalities.Length)]);
        return (firstName, lastName, nationality, gender);
    }
}
