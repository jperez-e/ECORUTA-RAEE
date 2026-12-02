namespace ECORUTA_RAEE.Models;

internal sealed record IndicadoresAmbientales(
    int Solicitudes, int Pendientes, double PesoVigente, long RegistrosResiduos, long UnidadesEquipos)
{
    public string UnidadesVisibles => PresentacionTexto.Cantidad(UnidadesEquipos,
        "unidad física registrada", "unidades físicas registradas");
}

internal sealed class ResumenJornadasAmbiental
{
    public int Programadas { get; set; }
    public int Canceladas { get; set; }
    public int SolicitudesAsignadas { get; set; }
    public int EnCurso { get; set; }
    public int Finalizadas { get; set; }
    public int Recogidas { get; set; }
    public int Incidencias { get; set; }
    public int Intentos { get; set; }
    public int PorConfirmar { get; set; }
    public int Confirmadas { get; set; }
    public int IncidenciasPendientes { get; set; }
    public int IncidenciasResueltas { get; set; }
    public int Inconformidades { get; set; }
    public int Reprogramadas { get; set; }
    public int Atendidas => Recogidas + Incidencias;
}

internal enum NivelAlertaZona { SinAlerta, Proxima, Lista }

internal sealed record ZonaAmbiental(ZonaDisponible Disponibilidad)
{
    private const double MinimoProximidad = 0.75;

    public string Zona => Disponibilidad.Zona;
    public string ZonaVisible => Disponibilidad.ZonaVisible;
    public int PendientesDisponibles => Disponibilidad.Cantidad;
    public double PesoDisponible => Disponibilidad.Peso;
    public double Avance => Math.Clamp(Math.Max(
        Disponibilidad.Umbrales.Cantidad > 0 ? (double)PendientesDisponibles / Disponibilidad.Umbrales.Cantidad : 0,
        Disponibilidad.Umbrales.Peso > 0 ? PesoDisponible / Disponibilidad.Umbrales.Peso : 0), 0, 1);
    public NivelAlertaZona Nivel => Clasificar(Disponibilidad, Avance);

    internal static NivelAlertaZona Clasificar(ZonaDisponible zona, double avance) =>
        zona.Cantidad == 0 ? NivelAlertaZona.SinAlerta
        : zona.AlcanzaUmbral ? NivelAlertaZona.Lista
        : avance >= MinimoProximidad ? NivelAlertaZona.Proxima : NivelAlertaZona.SinAlerta;

    public bool EsLista => Nivel == NivelAlertaZona.Lista;
    public string EstadoAlerta => Nivel switch
    {
        NivelAlertaZona.Lista => "Lista para generar jornada",
        NivelAlertaZona.Proxima => "Próxima al umbral",
        _ => "Sin alerta"
    };

    public string DetalleAlerta => EsLista
        ? $"{PendientesDisponibles} disponibles · {PesoDisponible:0.##} kg"
        : Disponibilidad.EstadoUmbral;
}

internal sealed class CategoriaAmbiental
{
    public string Categoria { get; set; } = string.Empty;
    public long Registros { get; set; }
    public long Unidades { get; set; }
    public double Peso { get; set; }
    public double ProporcionEquipos { get; set; }
}

internal sealed record PanelAmbiental(
    IndicadoresAmbientales Indicadores, ResumenJornadasAmbiental Jornadas, UmbralesJornada Umbrales,
    string NivelDistribucion, IReadOnlyList<PesoTerritorial> Distribucion, IReadOnlyList<ZonaAmbiental> Alertas,
    IReadOnlyList<CategoriaAmbiental> Categorias, int HistoricasPendientes, int SinCoordenadas,
    int UbicacionesPendientes, int CantidadElegible, double PesoElegible, int MunicipiosDisponibles)
{
    public bool SinSolicitudes => Indicadores.Solicitudes == 0 && Jornadas.Programadas == 0 && Jornadas.Canceladas == 0 &&
        Jornadas.EnCurso == 0 && Jornadas.Finalizadas == 0;
    public string PendientesVisibles => PresentacionTexto.Cantidad(Indicadores.Pendientes,
        "solicitud en estado Pendiente", "solicitudes en estado Pendiente");
    public string ProgramadasVisibles => PresentacionTexto.Cantidad(Jornadas.SolicitudesAsignadas,
        "solicitud con recogida programada", "solicitudes con recogida programada");
    public string ElegiblesVisibles => PresentacionTexto.Cantidad(CantidadElegible, "solicitud elegible", "solicitudes elegibles");
    public string MunicipiosVisibles => PresentacionTexto.Cantidad(MunicipiosDisponibles,
        "municipio listo para programar", "municipios listos para programar");
    public string SinCoordenadasVisibles => PresentacionTexto.Cantidad(SinCoordenadas,
        "solicitud sin punto válido", "solicitudes sin punto válido");
    public string HistoricasVisibles => PresentacionTexto.Cantidad(HistoricasPendientes,
        "solicitud histórica sin territorio confirmado", "solicitudes históricas sin territorio confirmado");
    public string CanceladasVisibles => PresentacionTexto.Cantidad(Jornadas.Canceladas, "jornada cancelada", "jornadas canceladas");
}

internal sealed record PesoTerritorial(string? Id, string Nombre, int Solicitudes, double Peso, double Proporcion)
{
    public string SolicitudesVisibles => PresentacionTexto.Cantidad(Solicitudes, "solicitud", "solicitudes");
}
