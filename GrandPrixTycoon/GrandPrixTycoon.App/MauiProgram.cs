using GrandPrixTycoon.App.Infrastructure;
using GrandPrixTycoon.Application.Countries;
using GrandPrixTycoon.Application.Personnel;
using GrandPrixTycoon.Application.Contracts;
using GrandPrixTycoon.Infrastructure.Contracts;
using GrandPrixTycoon.Application.Teams;
using GrandPrixTycoon.Infrastructure.Countries;
using GrandPrixTycoon.Infrastructure.Teams;
using GrandPrixTycoon.Infrastructure.Personnel;
using Microsoft.Extensions.Logging;
using MudBlazor.Services;

namespace GrandPrixTycoon.App
{
    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp()
        {
            var builder = MauiApp.CreateBuilder();
            builder
                .UseMauiApp<App>()
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                });

            builder.Services.AddMauiBlazorWebView();
            builder.Services.AddMudServices();

#if DEBUG
            builder.Services.AddBlazorWebViewDeveloperTools();
    		builder.Logging.AddDebug();
#endif

            builder.Services.AddSingleton<ICountryJsonSource>(_ =>
                new MauiRawCountryJsonSource("data/countries.json"));

            builder.Services.AddSingleton<ICountryCatalog, JsonCountryCatalog>();

            builder.Services.AddSingleton<ITeamJsonSource>(_ =>
                new MauiRawTeamJsonSource("data/teams.json"));

            builder.Services.AddSingleton<ITeamCatalog, JsonTeamCatalog>();

            var contractPath = Path.Combine(FileSystem.AppDataDirectory, "contracts.json");
            builder.Services.AddSingleton<IContractStore>(_ => new FileContractStore(contractPath, ContractSeedData.CreateJson));
            builder.Services.AddSingleton<IContractRepository, JsonContractRepository>();
            builder.Services.AddSingleton<ContractService>();

            builder.Services.AddSingleton<IPersonnelJsonSource>(_ =>
                new MauiRawPersonnelJsonSource("data/personnel.json"));

            builder.Services.AddSingleton<IPersonnelCatalog, JsonPersonnelCatalog>();
            return builder.Build();
        }
    }
}
