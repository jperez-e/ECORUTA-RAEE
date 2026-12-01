
using Microsoft.Extensions.Logging;

namespace ECORUTA_RAEE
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
                    fonts.AddFont("manrope-regular.ttf", "ManropeRegular");
                    fonts.AddFont("manrope-medium.ttf", "ManropeMedium");
                    fonts.AddFont("manrope-semibold.ttf", "ManropeSemiBold");
                    fonts.AddFont("manrope-bold.ttf", "ManropeBold");
                });

#if DEBUG
            builder.Logging.AddDebug();
#endif
#if ANDROID
            builder.ConfigureMauiHandlers(handlers => handlers.AddHandler<AppShell, ShellEcoRutaRenderer>());
#endif

            return builder.Build();
        }
    }
}
