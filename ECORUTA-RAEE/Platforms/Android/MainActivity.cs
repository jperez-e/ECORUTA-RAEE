
using Android.App;
using Android.Content.PM;
using Android.Content.Res;
using Android.OS;
using AndroidX.Core.View;

namespace ECORUTA_RAEE
{
    [Activity(
        Theme = "@style/Maui.SplashTheme",
        MainLauncher = true,
        LaunchMode = LaunchMode.SingleTop,
        ConfigurationChanges =
            ConfigChanges.ScreenSize |
            ConfigChanges.Orientation |
            ConfigChanges.UiMode |
            ConfigChanges.ScreenLayout |
            ConfigChanges.SmallestScreenSize |
            ConfigChanges.Density)]
    public class MainActivity : MauiAppCompatActivity
    {
        protected override void OnCreate(
            Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);

            ConfigurarBarraEstado();
        }

        public override void OnConfigurationChanged(Configuration newConfig)
        {
            base.OnConfigurationChanged(newConfig);
            ConfigurarBarraEstado();
        }

        private void ConfigurarBarraEstado()
        {
            if (Window is not { DecorView: { } fondo } ventana ||
                WindowCompat.GetInsetsController(ventana, fondo) is not { } controlador)
                return;
            bool oscuro = (Resources!.Configuration!.UiMode & UiMode.NightMask) == UiMode.NightYes;
            // Shell usa una cabecera institucional oscura incluso en tema claro.
            controlador.AppearanceLightStatusBars = false;
            controlador.AppearanceLightNavigationBars = !oscuro;
        }

        public void AplicarContrasteBarras(bool iconosEstadoOscuros, bool iconosNavegacionOscuros)
        {
            if (Window is not { DecorView: { } fondo } ventana ||
                WindowCompat.GetInsetsController(ventana, fondo) is not { } controlador)
                return;
            controlador.AppearanceLightStatusBars = iconosEstadoOscuros;
            controlador.AppearanceLightNavigationBars = iconosNavegacionOscuros;
        }

        public void RestaurarBarrasShell()
        {
            bool oscuro = (Resources!.Configuration!.UiMode & UiMode.NightMask) == UiMode.NightYes;
            AplicarContrasteBarras(iconosEstadoOscuros: false, iconosNavegacionOscuros: !oscuro);
        }
    }
}
