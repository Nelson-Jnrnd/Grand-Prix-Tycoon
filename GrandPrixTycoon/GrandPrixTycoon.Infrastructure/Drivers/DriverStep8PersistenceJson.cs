using System.Text.Json;
using System.Text.Json.Serialization;

namespace GrandPrixTycoon.Infrastructure.Drivers;

internal static class DriverStep8PersistenceJson
{
    public static readonly JsonSerializerOptions Options = BuildOptions();

    private static JsonSerializerOptions BuildOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }
}
