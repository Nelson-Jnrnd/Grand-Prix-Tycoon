using GrandPrixTycoon.App.Infrastructure;
using GrandPrixTycoon.Application.Countries;
using GrandPrixTycoon.Infrastructure.Countries;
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

            return builder.Build();
        }
    }
}
