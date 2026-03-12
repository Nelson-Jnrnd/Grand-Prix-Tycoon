namespace GrandPrixTycoon.Application.Game.RaceWeekend;

internal static class StableRandom
{
    public static int Seed(params object?[] parts)
    {
        unchecked
        {
            var hash = (int)2166136261;

            foreach (var part in parts)
            {
                var text = part?.ToString() ?? "null";
                foreach (var ch in text)
                {
                    hash ^= ch;
                    hash *= 16777619;
                }

                hash ^= 31;
                hash *= 16777619;
            }

            return hash == int.MinValue ? int.MaxValue : Math.Abs(hash);
        }
    }

    public static double Value01(params object?[] parts)
    {
        var seed = Seed(parts);
        return new Random(seed).NextDouble();
    }

    public static double Range(double min, double max, params object?[] parts)
    {
        return min + (Value01(parts) * (max - min));
    }
}
