using GrandPrixTycoon.Infrastructure.Personnel;
using System;
using System.Collections.Generic;
using System.Text;

namespace GrandPrixTycoon.App.Infrastructure
{
    internal sealed class MauiRawPersonnelJsonSource : IPersonnelJsonSource
    {
        private readonly string _relativePath;

        public MauiRawPersonnelJsonSource(string relativePath)
        {
            _relativePath = relativePath;
        }
        public async Task<Stream> OpenAsync(CancellationToken ct = default)
        {
            return await FileSystem.OpenAppPackageFileAsync(_relativePath);
        }
    }
}
