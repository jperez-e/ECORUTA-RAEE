using CommunityToolkit.Mvvm.ComponentModel;
using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;
using SQLite;

namespace ECORUTA_RAEE.ViewModels;

internal sealed class PortadaDemoViewModel(RolUsuario perfil) : ObservableObject
{
    internal PortadaSolicitudesCiudadanas? PortadaCiudadana { get; private set; }
    internal PortadaRecolector? PortadaCampo { get; private set; }
    internal IReadOnlyList<AlertaGestion> AlertasGestion { get; private set; } = [];
    internal PanelAmbiental? Panel { get; private set; }

    internal Task<bool> CargarAsync() => perfil == RolUsuario.Recolector
        ? CargarCampoAsync()
        : OperacionBaseDatos.EjecutarAsync(async () =>
    {
        switch (perfil)
        {
            case RolUsuario.Ciudadano:
                PortadaCiudadana = await SolicitudService.Instancia.ObtenerPortadaCiudadanaAsync();
                break;
            case RolUsuario.Gestor:
                (Panel, AlertasGestion) = await EstadisticasAmbientalesService.Instancia.ObtenerGestionAsync();
                break;
        }
    });

    private async Task<bool> CargarCampoAsync()
    {
        try
        {
            PortadaCampo = await JornadaService.Instancia.ObtenerResumenPortadaCampoAsync();
            return true;
        }
        catch (Exception error) when (error is SQLiteException or IOException or InvalidOperationException
            or TypeInitializationException or DllNotFoundException or UnauthorizedAccessException)
        {
            PortadaCampo = null;
            var causa = error.GetBaseException();
            string codigo = causa is SQLiteException sqlite ? $" sqlite={(int)sqlite.Result}" : "";
            System.Diagnostics.Debug.WriteLine($"EcoRuta.PortadaCampo: ObtenerResumenPortadaCampoAsync error={causa.GetType().Name}{codigo}");
            return false;
        }
    }
}
