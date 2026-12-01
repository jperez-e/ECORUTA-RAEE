using ECORUTA_RAEE.Models;

namespace ECORUTA_RAEE.Services;

public partial class SolicitudService
{
    private static async Task ValidarTerritorioAsync(DireccionTerritorial territorio, bool obligatorio)
    {
        if (territorio.Vacia && !obligatorio)
            return;
        if (!territorio.EsValida(await ServicioTerritorial.Instancia.CargarAsync()))
            throw new TerritorioSolicitudInvalidoException();
    }

    internal async Task<bool> ConfirmarUbicacionTerritorialAsync(SolicitudRecoleccion original,
        DireccionTerritorial? territorio, PuntoRecogida? punto)
    {
        var actor = Autenticacion.Instancia.Exigir(RolUsuario.Ciudadano, RolUsuario.Gestor);
        if (territorio is { } seleccion)
            await ValidarTerritorioAsync(seleccion, obligatorio: true);

        var db = await Database.GetConnectionAsync();
        bool guardada = false;
        await db.RunInTransactionAsync(connection =>
        {
            var vigente = connection.Find<SolicitudRecoleccion>(original.Id);
            if (vigente is null || !PuedeConsultar(actor, vigente) || vigente.Estado != ElegibilidadRecogida.Pendiente ||
                vigente.Zona != original.Zona || vigente.SectorOtraZona != original.SectorOtraZona ||
                vigente.Territorio != original.Territorio ||
                vigente.Latitud != original.Latitud || vigente.Longitud != original.Longitud)
                return;

            // Este flujo solo confirma un territorio histórico o añade un punto que faltaba.
            if (territorio.HasValue && (vigente.TerritorioConfirmado || connection.ExecuteScalar<int>(
                    "SELECT EXISTS (SELECT 1 FROM JornadaSolicitudes WHERE SolicitudId = ? AND Activa = 1)", vigente.Id) != 0))
                return;
            if ((punto is not null && !vigente.UbicacionPendiente) || (punto is null && territorio is null))
                return;

            var direccion = territorio ?? vigente.Territorio;
            guardada = connection.Execute("""
                UPDATE Solicitudes SET MunicipioTerritorialId = ?, DistritoMunicipalId = ?, SectorLocalidad = ?,
                    Latitud = ?, Longitud = ? WHERE Id = ?
                """, direccion.MunicipioId, direccion.DistritoId, direccion.Sector?.Trim(),
                punto?.Latitud ?? vigente.Latitud, punto?.Longitud ?? vigente.Longitud, vigente.Id) == 1;
        });
        return guardada;
    }
}

internal sealed class TerritorioSolicitudInvalidoException()
    : InvalidOperationException("Revisa la provincia, el municipio, el distrito municipal y el sector de recogida.");
