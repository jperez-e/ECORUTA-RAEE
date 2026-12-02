using ECORUTA_RAEE.Services;

namespace ECORUTA_RAEE.Models;

internal enum FiltroGestion
{
    Todas, Disponibles, Programadas, SinUbicacion, OtraZona, ProgramadasSinTelefono,
    PorConfirmar, EnRevision, PorReprogramar, Completadas, Cerradas
}

public sealed class SolicitudGestion : SolicitudRecoleccion
{
    public long Unidades { get; set; }
    [SQLite.Ignore] public int RegistrosEquipos { get; internal set; }
    public DateTime? FechaProgramada { get; set; }
    public bool TieneTelefono { get; set; }
    public bool ReservaVigente { get; set; }
    public bool ProtegidaPorHistorial { get; set; }
    public bool TieneFecha => FechaProgramada.HasValue;
    public string ContactoVisible => TieneTelefono ? "Teléfono disponible" : "Sin teléfono registrado";
    public string ZonaVisible => LugarRecogida;
    public string UnidadesVisibles => PresentacionTexto.Cantidad(Unidades, "unidad física", "unidades físicas");
    public bool MostrarAvisoTerritorioAdicional => MostrarAvisoTerritorio && AvisoTerritorio != EstadoGestion;
    public string? EstadoCampo { get; set; }
    public string EstadoGestion => EstadoCampo ?? EstadoDe(this, EnJornadaActiva);

    internal static string EstadoDe(SolicitudRecoleccion solicitud, bool programada) =>
        programada ? "Programada" : solicitud.UbicacionPendiente ? "Ubicación pendiente"
        : solicitud.TerritorioConfirmado && !ElegibilidadRecogida.TerritorioValido(solicitud) ? "Territorio por revisar"
        : !solicitud.TerritorioConfirmado && solicitud.Zona == ElegibilidadRecogida.OtraZona ? "Territorio por confirmar"
        : ElegibilidadRecogida.EsElegible(solicitud) ? "Disponible para jornada" : solicitud.Estado;

    internal bool Coincide(FiltroGestion filtro) => filtro switch
    {
        FiltroGestion.Disponibles => (EstadoCampo is null or "Pendiente de reprogramación") && ElegibilidadRecogida.EsElegible(this),
        FiltroGestion.Programadas => EstadoCampo == "Programada" || (EstadoCampo is null && EnJornadaActiva),
        FiltroGestion.SinUbicacion => UbicacionPendiente,
        FiltroGestion.OtraZona => !TerritorioConfirmado && Zona.Equals(ElegibilidadRecogida.OtraZona, StringComparison.OrdinalIgnoreCase),
        FiltroGestion.ProgramadasSinTelefono => (EstadoCampo is "Programada" or "En recolección" || (EstadoCampo is null && EnJornadaActiva)) && !TieneTelefono,
        FiltroGestion.PorConfirmar => EstadoCampo == "Recogida pendiente de confirmación",
        FiltroGestion.EnRevision => EstadoCampo is "Incidencia" or "En revisión",
        FiltroGestion.PorReprogramar => EstadoCampo == "Pendiente de reprogramación",
        FiltroGestion.Completadas => EstadoCampo == "Completada",
        FiltroGestion.Cerradas => EstadoCampo == "Cerrada sin recogida confirmada",
        _ => true
    };
}

internal sealed record AlertaGestion(string Titulo, string Detalle, string Accion, string Icono,
    string? Zona = null, int? JornadaId = null, FiltroGestion? Filtro = null, string? MunicipioId = null)
{
    internal const string RutaSolicitudes = RutasCuenta.SolicitudesGestion;
    internal const string RutaJornada = "JornadaDetallePage";
    internal string Ruta => Filtro.HasValue ? RutaSolicitudes : RutaJornada;
    internal string Clave => Filtro.HasValue ? "Filtro" : JornadaId.HasValue ? "JornadaId" : MunicipioId is null ? "Zona" : "MunicipioId";
    internal object? Valor => Filtro.HasValue ? Filtro.Value : JornadaId.HasValue ? JornadaId.Value : MunicipioId ?? Zona;

    internal static IReadOnlyList<AlertaGestion> Crear(PanelAmbiental panel, IReadOnlyList<ResumenJornadaCampo> jornadas)
    {
        var alertas = panel.Alertas.Where(z => z.EsLista).Select(z =>
            new AlertaGestion($"{z.ZonaVisible} · Jornada disponible", z.DetalleAlerta, "Programar jornada", "listo",
                Zona: z.Zona, MunicipioId: z.Disponibilidad.MunicipioId)).ToList();
        foreach (var jornada in jornadas.Where(j => j.Orden != EstadoOrdenCampo.Vigente || j.UbicacionesIncompletas > 0))
        {
            var detalles = new List<string>();
            if (jornada.Orden != EstadoOrdenCampo.Vigente)
                detalles.Add(jornada.EstadoOrden);
            if (jornada.UbicacionesIncompletas > 0)
                detalles.Add($"{jornada.UbicacionesIncompletas} sin punto");
            alertas.Add(new($"{jornada.ZonaVisible} · {jornada.Fecha:dd/MM/yyyy}", string.Join(" · ", detalles),
                "Revisar jornada", "punto", JornadaId: jornada.Id));
        }
        if (panel.UbicacionesPendientes > 0)
            alertas.Add(new("Ubicaciones por completar", PresentacionTexto.Cantidad(panel.UbicacionesPendientes,
                "solicitud pendiente sin punto", "solicitudes pendientes sin punto"),
                "Ver solicitudes", "punto", Filtro: FiltroGestion.SinUbicacion));
        alertas.AddRange(panel.Alertas.Where(z => z.Nivel == NivelAlertaZona.Proxima).Select(z =>
            new AlertaGestion($"{z.ZonaVisible} · Próxima al umbral", z.DetalleAlerta, "Ver disponibilidad", "reloj",
                Zona: z.Zona, MunicipioId: z.Disponibilidad.MunicipioId)));
        int sinTelefono = jornadas.Sum(j => j.SinTelefono);
        if (sinTelefono > 0)
            alertas.Add(new("Solicitudes programadas sin teléfono", PresentacionTexto.Cantidad(sinTelefono,
                "parada requiere coordinación por otros medios", "paradas requieren coordinación por otros medios"),
                "Ver solicitudes programadas", "equipo", Filtro: FiltroGestion.ProgramadasSinTelefono));
        return alertas;
    }
}
