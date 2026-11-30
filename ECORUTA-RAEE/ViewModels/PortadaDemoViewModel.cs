using CommunityToolkit.Mvvm.ComponentModel;
using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;

namespace ECORUTA_RAEE.ViewModels;

internal sealed class PortadaDemoViewModel(RolUsuario perfil) : ObservableObject
{
    internal int TotalSolicitudes { get; private set; }
    internal double PesoSolicitudes { get; private set; }
    internal IReadOnlyList<ResumenSolicitudCiudadana> VistaCiudadana { get; private set; } = [];
    internal IReadOnlyList<ResumenJornadaCampo> PortadaCampo { get; private set; } = [];
    internal IReadOnlyList<AlertaGestion> AlertasGestion { get; private set; } = [];
    internal PanelAmbiental? Panel { get; private set; }

    internal Task<bool> CargarAsync() => OperacionBaseDatos.EjecutarAsync(async () =>
    {
        switch (perfil)
        {
            case RolUsuario.Ciudadano:
                var portada = await SolicitudService.Instancia.ObtenerPortadaCiudadanaAsync();
                TotalSolicitudes = portada.Total;
                PesoSolicitudes = portada.Peso;
                VistaCiudadana = portada.Recientes;
                break;
            case RolUsuario.Gestor:
                (Panel, AlertasGestion) = await EstadisticasAmbientalesService.Instancia.ObtenerGestionAsync();
                break;
            case RolUsuario.Recolector:
                PortadaCampo = await JornadaService.Instancia.ObtenerPortadaCampoAsync();
                break;
        }
    });
}
