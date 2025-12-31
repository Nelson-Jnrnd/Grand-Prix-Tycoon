using System;
using System.Collections.Generic;
using System.Text;

namespace Grand_prix_tycoon.Loader
{
    public enum AssetType
    {
        Flag,
        TeamLogo,
        PersonPortrait,
        SponsorLogo
    }

    public interface IImageResolver
    {
        /// <summary>
        /// Returns a URI that Blazor can use in img src (relative wwwroot path, file URI, or data URI).
        /// </summary>
        ValueTask<string?> ResolveAsync(AssetType type, string id, CancellationToken ct = default);
    }

}
