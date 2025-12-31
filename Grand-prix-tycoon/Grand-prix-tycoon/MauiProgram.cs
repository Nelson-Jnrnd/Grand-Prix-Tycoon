using GPT_Core.management.personnel.countries;
using Grand_prix_tycoon.Loader;
using Microsoft.Extensions.Logging;
using MudBlazor.Services;

namespace Grand_prix_tycoon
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

            builder.Services.AddSingleton<CountryRegistry>();
            builder.Services.AddSingleton<IStartupTask, CountryRegistryStartupTask>();
            builder.Services.AddSingleton<IImageResolver, WwwRootImageResolver>();
            builder.Services.AddSingleton<AppInitializer>();

            return builder.Build();
        }
    }
}
