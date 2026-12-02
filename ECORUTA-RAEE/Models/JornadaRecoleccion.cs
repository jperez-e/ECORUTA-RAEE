using SQLite;

namespace ECORUTA_RAEE.Models;

[Table("Jornadas")]
public class JornadaRecoleccion
{
    public const string Programada = "Programada";
    public const string Cancelada = "Cancelada";
    public const string EnCurso = "En curso";
    public const string Finalizada = "Finalizada";

    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    public string Zona { get; set; } = string.Empty;
    public string? MunicipioTerritorialId { get; set; }
    public DateTime FechaCreacion { get; set; }
    public DateTime FechaProgramada { get; set; }
    public string Estado { get; set; } = Programada;

    [Ignore]
    public string Nombre => $"Jornada · {ZonaVisible}";

    [Ignore] public string TipoAgrupacion => MunicipioTerritorialId is null ? "Zona histórica" : "Jornada municipal";
    [Ignore] public string ZonaVisible => MunicipioTerritorialId is null ? Zona : PresentacionTexto.NombreTerritorial(Zona);
    [Ignore] public string ParadasVisibles => PresentacionTexto.Cantidad(CantidadSolicitudes, "parada", "paradas");

    [Ignore]
    public IReadOnlyList<SolicitudRecoleccion> Solicitudes { get; internal set; } = Array.Empty<SolicitudRecoleccion>();

    [Ignore]
    public int CantidadSolicitudes => Solicitudes.Count;

    [Ignore] public long UnidadesEquipos { get; internal set; }
    [Ignore] internal HistorialRecolector? Responsable { get; set; }
    [Ignore] internal ProgresoJornada? Progreso { get; set; }
    [Ignore] internal IReadOnlyDictionary<int, ResultadoParada> Resultados { get; set; } = new Dictionary<int, ResultadoParada>();
    [Ignore] internal IReadOnlyDictionary<int, long> UnidadesPorSolicitud { get; set; } = new Dictionary<int, long>();

    [Ignore]
    public double PesoTotal => Solicitudes.Sum(solicitud => solicitud.PesoTotalEstimado);

    [Ignore]
    internal PlanificacionRuta? Ruta { get; set; }

    [Ignore]
    internal bool RutaDesactualizada { get; set; }
}
