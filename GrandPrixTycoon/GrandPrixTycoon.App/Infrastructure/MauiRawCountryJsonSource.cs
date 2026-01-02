using GrandPrixTycoon.Infrastructure.Countries;
using System;
using System.Collections.Generic;
using System.Text;

namespace GrandPrixTycoon.App.Infrastructure
{
    internal sealed class MauiRawCountryJsonSource : ICountryJsonSource
    {
        private readonly string _relativePath;

        public MauiRawCountryJsonSource(string relativePath)
        {
            _relativePath = relativePath;
        }

        public async Task<Stream> OpenAsync(CancellationToken ct = default)
        {
            return await FileSystem.OpenAppPackageFileAsync(_relativePath);
        }
    }
}
