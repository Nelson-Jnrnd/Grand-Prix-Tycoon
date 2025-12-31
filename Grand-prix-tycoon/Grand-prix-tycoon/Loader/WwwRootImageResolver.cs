using System;
using System.Collections.Generic;
using System.Text;

namespace Grand_prix_tycoon.Loader
{
    public sealed class WwwRootImageResolver : IImageResolver
    {
        public ValueTask<string?> ResolveAsync(AssetType type, string id, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(id))
                return ValueTask.FromResult<string?>(null);

            var safeId = id.Trim().ToLowerInvariant();

            var path = type switch
            {
                AssetType.Flag => $"assets/flags/{safeId}.svg",
                AssetType.TeamLogo => $"assets/teams/{safeId}.svg",
                AssetType.PersonPortrait => $"assets/persons/{safeId}.jpg",
                AssetType.SponsorLogo => $"assets/sponsors/{safeId}.svg",
                _ => null
            };

            return ValueTask.FromResult(path);
        }
    }

}
