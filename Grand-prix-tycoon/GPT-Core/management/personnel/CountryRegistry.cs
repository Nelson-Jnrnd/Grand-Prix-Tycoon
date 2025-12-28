using System;
using System.Collections.Generic;
using System.Text;

namespace GPT_Core.management.personnel
{
    public static class CountryRegistry
    {
        private static readonly Dictionary<string, Country> _countries = new()
        {
            ["FR"] = new Country("FR", "France"),
            ["DE"] = new Country("DE", "Germany"),
            ["IT"] = new Country("IT", "Italy"),
            ["UK"] = new Country("UK", "United Kingdom"),
            ["US"] = new Country("US", "United States"),
        };

        public static Country Get(string code)
            => _countries[code];

        public static IReadOnlyCollection<Country> All
            => _countries.Values;
    }

}
