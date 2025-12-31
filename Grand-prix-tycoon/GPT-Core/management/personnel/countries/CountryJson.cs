using System.Text.Json.Serialization;

namespace GPT_Core.management.personnel
{
    internal sealed class CountryJson
    {
        [JsonPropertyName("iso2")]
        public string? Iso2 { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }

        // Your JSON uses "region"
        [JsonPropertyName("region")]
        public string? Region { get; set; }

        // Your JSON uses "flag_asset"
        [JsonPropertyName("flag_asset")]
        public string? FlagAsset { get; set; }
    }
}
