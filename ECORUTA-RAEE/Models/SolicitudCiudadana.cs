namespace ECORUTA_RAEE.Models;

internal sealed record SolicitudCiudadana(SolicitudRecoleccion Solicitud,
    IReadOnlyList<ResiduoElectronico> Equipos, DateTime? FechaProgramada = null)
    : ResumenSolicitudCiudadana(Solicitud, Equipos.Count, Equipos.Sum(equipo => (long)equipo.Cantidad), FechaProgramada);

internal record ResumenSolicitudCiudadana(SolicitudRecoleccion Solicitud, int Registros, long Unidades,
    DateTime? FechaProgramada)
{
    internal string ResumenEquipos => $"{Registros} registros · {Unidades} unidades · {Solicitud.PesoTotalEstimado:0.##} kg";

    internal string EstadoVisual => FechaProgramada.HasValue ? "Programada"
        : Solicitud.UbicacionPendiente ? "Ubicación pendiente"
        : !ElegibilidadRecogida.ZonaAdmitida(Solicitud.Zona) ? "Fuera de agrupación"
        : Solicitud.Estado == ElegibilidadRecogida.Pendiente ? "En espera" : "Registrada";

    internal string ProximoPaso => FechaProgramada.HasValue
        ? Solicitud.UbicacionPendiente
            ? "Hay una fecha programada. Completa el punto de recogida."
            : "Consulta la fecha y la referencia de recogida."
        : !ElegibilidadRecogida.ZonaAdmitida(Solicitud.Zona)
            ? Solicitud.UbicacionPendiente
                ? "Completa el punto de recogida cuando tengas conexión. Esta zona está fuera de la agrupación automática actual."
                : "Esta zona está fuera de la agrupación automática actual."
            : Solicitud.UbicacionPendiente
                ? "Completa el punto de recogida cuando tengas conexión. Se necesita para programar una jornada automática."
                : "Tu ubicación está completa. Consulta aquí cuando se programe una jornada.";

    internal bool PuedeCompletarPunto =>
        Solicitud.UbicacionPendiente && Solicitud.Estado == ElegibilidadRecogida.Pendiente;

    internal string ZonaConSector => string.IsNullOrWhiteSpace(Solicitud.SectorOtraZona)
        ? Solicitud.Zona : $"{Solicitud.Zona} · {Solicitud.SectorOtraZona}";
}
