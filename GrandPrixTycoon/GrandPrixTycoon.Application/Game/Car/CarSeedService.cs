using GrandPrixTycoon.Application.Entries;
using GrandPrixTycoon.Application.Game.Rules;
using GrandPrixTycoon.Domain.Game;
using GrandPrixTycoon.Domain.Management.Car;
using GrandPrixTycoon.Domain.Management.Finance;

namespace GrandPrixTycoon.Application.Game.Car;

public sealed class CarSeedService : ICarSeedService
{
    private readonly ICarRepository _carRepository;
    private readonly ISeasonEntryCatalog _seasonEntryCatalog;
    private readonly ISeriesSlugResolver _slugResolver;

    public CarSeedService(
        ICarRepository carRepository,
        ISeasonEntryCatalog seasonEntryCatalog,
        ISeriesSlugResolver slugResolver)
    {
        _carRepository = carRepository ?? throw new ArgumentNullException(nameof(carRepository));
        _seasonEntryCatalog = seasonEntryCatalog ?? throw new ArgumentNullException(nameof(seasonEntryCatalog));
        _slugResolver = slugResolver ?? throw new ArgumentNullException(nameof(slugResolver));
    }

    public async Task SeedIfEmptyAsync(GameSession session, CancellationToken ct = default)
    {
        var existing = await _carRepository.GetAllPartsAsync(session.Id, ct).ConfigureAwait(false);
        if (existing.Count > 0) return;

        var slug = await _slugResolver.ResolveSlugAsync(session.SeriesId, ct).ConfigureAwait(false);
        var profile = SeriesDevelopmentProfiles.GetProfile(slug);

        var entries = await _seasonEntryCatalog
            .GetBySeasonIdAsync(session.CurrentSeasonId, ct).ConfigureAwait(false);

        var teamsWithIds = entries
            .Where(e => e.TeamId.HasValue && !string.IsNullOrWhiteSpace(e.TeamName))
            .DistinctBy(e => e.TeamId)
            .ToList();

        var rng = new Random(session.Id.GetHashCode());
        var totalTeams = teamsWithIds.Count;

        // Energy Deployment only in ERS / hybrid series
        var hasEnergyDeployment = slug == SeriesSlug.F1 || slug == SeriesSlug.FormulaE;

        for (int i = 0; i < totalTeams; i++)
        {
            var entry = teamsWithIds[i];
            var teamId = entry.TeamId!.Value;
            var tier = ClassifyTier(i, totalTeams);

            foreach (var category in Enum.GetValues<PartCategory>())
            {
                var isDevelopable = profile.DevelopableCategories.Contains(category);
                var part = GeneratePart(teamId, category, tier, isDevelopable,
                    hasEnergyDeployment, session.CurrentDate, rng);

                await _carRepository.AddPartAsync(session.Id, part, ct).ConfigureAwait(false);
            }
        }
    }

    private static PartSpec GeneratePart(
        int teamId, PartCategory category, TeamFinancialTier tier,
        bool isDevelopable, bool hasEnergyDeployment,
        DateOnly currentDate, Random rng)
    {
        // Rating ranges: spec parts are uniform; developable parts differ by tier
        var (baseMin, baseMax) = isDevelopable
            ? tier switch
            {
                TeamFinancialTier.TopTeam    => (55, 75),
                TeamFinancialTier.Backmarker => (30, 50),
                _                            => (40, 60)
            }
            : (50, 55);

        var weights = PartAttributeMapping.GetWeights(category);
        var contributions = new Dictionary<CarAttribute, int>();

        foreach (var (attr, _) in weights)
        {
            if (attr == CarAttribute.EnergyDeployment && !hasEnergyDeployment)
                continue;

            var value = rng.Next(baseMin, baseMax + 1) + rng.Next(-5, 6);
            contributions[attr] = Math.Clamp(value, 1, 99);
        }

        var reliabilityRating = rng.Next(baseMin, baseMax + 1);

        return new PartSpec(
            Guid.NewGuid(),
            teamId,
            category,
            version: 1,
            name: $"{FormatCategoryName(category)} Mk1",
            contributions,
            reliabilityRating,
            currentDate);
    }

    private static TeamFinancialTier ClassifyTier(int positionIndex, int totalTeams)
    {
        if (totalTeams <= 0) return TeamFinancialTier.Midfield;
        var percent = (double)positionIndex / totalTeams;
        return percent switch
        {
            < 0.3 => TeamFinancialTier.TopTeam,
            < 0.7 => TeamFinancialTier.Midfield,
            _     => TeamFinancialTier.Backmarker
        };
    }

    internal static string FormatCategoryName(PartCategory cat) => cat switch
    {
        PartCategory.FrontWing  => "Front Wing",
        PartCategory.RearWing   => "Rear Wing",
        PartCategory.PowerUnit  => "Power Unit",
        _                       => cat.ToString()
    };
}
