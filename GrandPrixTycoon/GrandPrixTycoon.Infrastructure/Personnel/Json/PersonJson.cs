using GrandPrixTycoon.Domain.Management.Personnel;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json.Serialization;

namespace GrandPrixTycoon.Infrastructure.Personnel.Json
{
    internal sealed class PersonJson
    {
        [JsonPropertyName("pageId")]
        public long PageId { get; set; }
        [JsonPropertyName("firstName")]
        public required string FirstName { get; set; }
        [JsonPropertyName("lastName")]
        public required string LastName { get; set; }
        [JsonPropertyName("dateOfBirth")]
        public DateOnly DateOfBirth { get; set; }
        [JsonPropertyName("nationalityIso2")]
        public required string NationalityIso2 { get; set; }
        [JsonPropertyName("gender")]
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public Gender Gender { get; set; }
    }
}
