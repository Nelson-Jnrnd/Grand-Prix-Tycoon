using System.Text.Json.Serialization;

namespace GrandPrixTycoon.Infrastructure.Countries.Json
{
    internal sealed class CountryJson
    {
        [JsonPropertyName("iso2")]
        public string? Iso2 { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("region")]
        public string? Region { get; set; }

        [JsonPropertyName("flag_asset")]
        public string? FlagAsset { get; set; }
    }
}
