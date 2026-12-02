namespace ECORUTA_RAEE.Models;

internal sealed record SolicitudCiudadana(SolicitudRecoleccion Solicitud,
    IReadOnlyList<ResiduoElectronico> Equipos, DateTime? FechaProgramada = null, string? RecolectorResponsable = null)
    : ResumenSolicitudCiudadana(Solicitud, Equipos.Count, Equipos.Sum(equipo => (long)equipo.Cantidad), FechaProgramada)
{
    internal int? JornadaParaResponder { get; init; }
    internal IReadOnlyList<IntentoRecogida> Intentos { get; init; } = [];
}

internal record ResumenSolicitudCiudadana(SolicitudRecoleccion Solicitud, int Registros, long Unidades,
    DateTime? FechaProgramada)
{
    internal string? EstadoCampo { get; init; }
    internal long? FechaResultadoUtc { get; init; }
    internal string ResumenEquipos =>
        $"{PresentacionTexto.Cantidad(Registros, "registro", "registros")} · {ParadaCampo.UnidadesVisibles(Unidades)} · {Solicitud.PesoTotalEstimado:0.##} kg";

    internal string EstadoVisual => EstadoCampo ?? (FechaProgramada.HasValue ? "Programada"
        : Solicitud.UbicacionPendiente ? "Ubicación pendiente"
        : Solicitud.TerritorioConfirmado
            ? !ElegibilidadRecogida.TerritorioValido(Solicitud) ? "Territorio por revisar"
                : Solicitud.Estado == ElegibilidadRecogida.Pendiente ? "En espera" : "Registrada"
        : !ElegibilidadRecogida.ZonaAdmitida(Solicitud.Zona) ? "Territorio por confirmar"
        : Solicitud.Estado == ElegibilidadRecogida.Pendiente ? "En espera" : "Registrada");

    internal string ProximoPaso => EstadoCampo switch
    {
        "Recogida pendiente de confirmación" => "El recolector registró la recogida. Está pendiente de confirmación ciudadana.",
        "Incidencia" => "El recolector registró una incidencia. El gestor puede consultar el resultado.",
        "En recolección" => "La jornada está en curso.",
        "En revisión" => "El gestor revisará el resultado de la recogida.",
        "Completada" => "Confirmaste la recogida de tus equipos.",
        "Pendiente de reprogramación" => "El gestor autorizó un nuevo intento. La fecha está pendiente.",
        "Cerrada sin recogida confirmada" => "El gestor cerró el caso sin confirmación de recogida.",
        _ => PasoProgramacion
    };

    private string PasoProgramacion => FechaProgramada.HasValue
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
        EstadoCampo is null or "Programada" && Solicitud.UbicacionPendiente && Solicitud.Estado == ElegibilidadRecogida.Pendiente;

    internal bool PuedeConfirmarTerritorio => !FechaProgramada.HasValue && !Solicitud.TerritorioConfirmado &&
        Solicitud.Estado == ElegibilidadRecogida.Pendiente;
    internal bool PuedeGestionarUbicacion => PuedeCompletarPunto || PuedeConfirmarTerritorio;
    internal string ZonaConSector => Solicitud.LugarRecogida;
}
