using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;

namespace ECORUTA_RAEE.ViewModels;

internal sealed class SolicitudesCiudadanasViewModel : ListadoPaginadoViewModel<ResumenSolicitudCiudadana>
{
    private protected override Task<PaginaSolicitudes<ResumenSolicitudCiudadana>> BuscarAsync(
        int pagina, string texto, CancellationToken cancelar) =>
        SolicitudService.Instancia.ObtenerPaginaCiudadanaAsync(pagina, texto, cancelar, Territorio.Ambito);

    protected override bool Equivalentes(IReadOnlyList<ResumenSolicitudCiudadana> anterior,
        IReadOnlyList<ResumenSolicitudCiudadana> nueva) =>
        anterior.Select(Valores).SequenceEqual(nueva.Select(Valores));

    private static object Valores(ResumenSolicitudCiudadana fila)
    {
        var s = fila.Solicitud;
        return (s.Id, s.CodigoSolicitud, fila.ZonaConSector, s.DireccionReferencia, s.Estado,
            s.Latitud, s.Longitud, s.PesoTotalEstimado, fila.FechaProgramada, fila.Registros, fila.Unidades);
    }
}
