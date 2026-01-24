using System.Text.Json.Serialization;

namespace GrandPrixTycoon.Infrastructure.Teams.Json
{
    internal sealed class TeamJson
    {
        [JsonPropertyName("code")]
        public string? Code { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("flag_asset")]
        public string? FlagAsset { get; set; }
    }
}
