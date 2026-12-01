using CommunityToolkit.Mvvm.ComponentModel;
using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;

namespace ECORUTA_RAEE.ViewModels;

internal sealed class PortadaDemoViewModel(RolUsuario perfil) : ObservableObject
{
    internal PortadaSolicitudesCiudadanas? PortadaCiudadana { get; private set; }
    internal PortadaRecolector? PortadaCampo { get; private set; }
    internal IReadOnlyList<AlertaGestion> AlertasGestion { get; private set; } = [];
    internal PanelAmbiental? Panel { get; private set; }

    internal Task<bool> CargarAsync() => OperacionBaseDatos.EjecutarAsync(async () =>
    {
        switch (perfil)
        {
            case RolUsuario.Ciudadano:
                PortadaCiudadana = await SolicitudService.Instancia.ObtenerPortadaCiudadanaAsync();
                break;
            case RolUsuario.Gestor:
                (Panel, AlertasGestion) = await EstadisticasAmbientalesService.Instancia.ObtenerGestionAsync();
                break;
            case RolUsuario.Recolector:
                PortadaCampo = await JornadaService.Instancia.ObtenerResumenPortadaCampoAsync();
                break;
        }
    });
}
