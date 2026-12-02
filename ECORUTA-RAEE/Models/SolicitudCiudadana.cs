namespace ECORUTA_RAEE.Models;

internal sealed record SolicitudCiudadana(SolicitudRecoleccion Solicitud,
    IReadOnlyList<ResiduoElectronico> Equipos, DateTime? FechaProgramada = null, string? RecolectorResponsable = null)
    : ResumenSolicitudCiudadana(Solicitud, Equipos.Count, Equipos.Sum(equipo => (long)equipo.Cantidad), FechaProgramada);

internal record ResumenSolicitudCiudadana(SolicitudRecoleccion Solicitud, int Registros, long Unidades,
    DateTime? FechaProgramada)
{
    internal string ResumenEquipos =>
        $"{PresentacionTexto.Cantidad(Registros, "registro", "registros")} · {ParadaCampo.UnidadesVisibles(Unidades)} · {Solicitud.PesoTotalEstimado:0.##} kg";

    internal string EstadoVisual => FechaProgramada.HasValue ? "Programada"
        : Solicitud.UbicacionPendiente ? "Ubicación pendiente"
        : Solicitud.TerritorioConfirmado
            ? !ElegibilidadRecogida.TerritorioValido(Solicitud) ? "Territorio por revisar"
                : Solicitud.Estado == ElegibilidadRecogida.Pendiente ? "En espera" : "Registrada"
        : !ElegibilidadRecogida.ZonaAdmitida(Solicitud.Zona) ? "Territorio por confirmar"
        : Solicitud.Estado == ElegibilidadRecogida.Pendiente ? "En espera" : "Registrada";

    internal string ProximoPaso => FechaProgramada.HasValue
        ? Solicitud.UbicacionPendiente
            ? "Hay una fecha programada. Completa el punto de recogida."
            : "Consulta la fecha y la referencia de recogida."
        : Solicitud.TerritorioConfirmado
            ? Solicitud.UbicacionPendiente
                ? "Completa el punto de recogida para que el gestor pueda considerar tu solicitud."
                : !ElegibilidadRecogida.TerritorioValido(Solicitud)
                    ? "El gestor debe revisar el territorio antes de programar la recogida."
                    : "Consulta aquí cuando se programe la recogida en tu municipio."
        : !ElegibilidadRecogida.ZonaAdmitida(Solicitud.Zona)
            ? Solicitud.UbicacionPendiente
                ? "Confirma el territorio y agrega el punto de recogida."
                : "Confirma el territorio para que el gestor pueda considerar la solicitud."
            : Solicitud.UbicacionPendiente
                ? "Completa el punto de recogida cuando tengas conexión. Se necesita para programar una jornada automática."
                : "Tu ubicación está completa. Consulta aquí cuando se programe una jornada.";

    internal bool PuedeCompletarPunto =>
        Solicitud.UbicacionPendiente && Solicitud.Estado == ElegibilidadRecogida.Pendiente;

    internal bool PuedeConfirmarTerritorio => !FechaProgramada.HasValue && !Solicitud.TerritorioConfirmado &&
        Solicitud.Estado == ElegibilidadRecogida.Pendiente;
    internal bool PuedeGestionarUbicacion => PuedeCompletarPunto || PuedeConfirmarTerritorio;
    internal string ZonaConSector => Solicitud.LugarRecogida;
}
