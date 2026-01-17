namespace GrandPrixTycoon.Domain.Management.Countries
{
    public sealed record Country(Iso2 Iso2, string Name, TalentRegion Region, string FlagAsset);
}
