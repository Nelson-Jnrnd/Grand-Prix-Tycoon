namespace GrandPrixTycoon.Application.Game.Rules;

/// <summary>
/// Well-known series slugs used to identify series in the rules dataset.
/// Mapped to database series IDs at runtime via ISeriesSlugResolver.
/// </summary>
public static class SeriesSlug
{
    public const string F1 = "f1";
    public const string F2 = "f2";
    public const string F3 = "f3";
    public const string FormulaE = "fe";
    public const string IndyCar = "indycar";
}
