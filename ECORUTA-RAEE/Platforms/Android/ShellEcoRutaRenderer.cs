using Android.Views;
using Microsoft.Maui.Controls.Handlers.Compatibility;
using Microsoft.Maui.Controls.Platform.Compatibility;

namespace ECORUTA_RAEE;

public sealed class ShellEcoRutaRenderer : ShellRenderer
{
    protected override IShellItemRenderer CreateShellItemRenderer(ShellItem shellItem) => new BarraPestanas(this);

    private sealed class BarraPestanas(IShellContext context) : ShellItemRenderer(context)
    {
        protected override void SetupMenu(IMenu menu, int maxBottomItems, ShellItem shellItem)
        {
            base.SetupMenu(menu, maxBottomItems, shellItem);
            if (!OperatingSystem.IsAndroidVersionAtLeast(26))
                return;

            // Solo se acorta la etiqueta material de Android. Shell conserva el título del destino y del Flyout.
            for (int indice = 0; indice < menu.Size(); indice++)
            {
                var entrada = menu.GetItem(indice);
                if (entrada?.TitleFormatted?.ToString() == AppShell.TituloEstadisticas)
                {
                    entrada.SetTitle("Datos");
                    entrada.SetContentDescription(AppShell.TituloEstadisticas);
                    break;
                }
            }
        }
    }
}
