using ECORUTA_RAEE.Models;
using SQLite;

namespace ECORUTA_RAEE.Services;

internal sealed class EstadisticasAmbientalesService
{
    public static EstadisticasAmbientalesService Instancia { get; } = new();
    private EstadisticasAmbientalesService() { }

    public async Task<PanelAmbiental> ObtenerAsync(AmbitoTerritorial territorio = default, CancellationToken cancelar = default)
    {
        Autenticacion.Instancia.Exigir(RolUsuario.Gestor);
        cancelar.ThrowIfCancellationRequested();
        var db = await EcoRutaDatabase.Instance.GetConnectionAsync().WaitAsync(cancelar);
        PanelAmbiental panel = null!;
        await db.RunInTransactionAsync(connection =>
        {
            cancelar.ThrowIfCancellationRequested();
            panel = LeerPanel(connection, territorio);
        });
        cancelar.ThrowIfCancellationRequested();
        return panel;
    }

    internal async Task<(PanelAmbiental Panel, IReadOnlyList<AlertaGestion> Alertas)> ObtenerGestionAsync()
    {
        Autenticacion.Instancia.Exigir(RolUsuario.Gestor);
        var db = await EcoRutaDatabase.Instance.GetConnectionAsync();
        PanelAmbiental panel = null!;
        IReadOnlyList<AlertaGestion> alertas = [];
        await db.RunInTransactionAsync(connection =>
        {
            panel = LeerPanel(connection, default);
            alertas = AlertaGestion.Crear(panel, JornadaService.LeerPortadaCampo(connection));
        });
        return (panel, alertas);
    }

    internal static PanelAmbiental LeerPanel(SQLiteConnection c, AmbitoTerritorial territorio)
    {
        var argumentos = new List<object>();
        string condicion = territorio.Condicion("s", argumentos);
        var catalogo = ServicioTerritorial.Instancia.CatalogoCargado!;
        bool porDistrito = territorio.Municipio is { } municipio &&
            catalogo.ObtenerDistritosMunicipales(municipio).Count > 0;
        string clave = porDistrito ? "COALESCE(s.DistritoMunicipalId, '')"
            : territorio.Provincia is not null ? "s.MunicipioTerritorialId"
            : "CASE WHEN s.MunicipioTerritorialId IS NOT NULL THEN COALESCE(ecoruta_provincia(s.MunicipioTerritorialId), '?') END";
        var totales = c.Query<TotalTerritorial>($"""
            SELECT {clave} AS Id, COUNT(*) AS Solicitudes, SUM(s.PesoTotalEstimado) AS Peso,
                   COUNT(CASE WHEN s.Estado = 'Pendiente' THEN 1 END) AS Pendientes,
                   COUNT(CASE WHEN s.MunicipioTerritorialId IS NULL THEN 1 END) AS Historicas,
                   COUNT(CASE WHEN NOT ({JornadaService.PuntoValidoSql}) THEN 1 END) AS SinPunto,
                   COUNT(CASE WHEN s.Estado = 'Pendiente' AND NOT ({JornadaService.PuntoValidoSql}) THEN 1 END) AS PorCompletar
            FROM Solicitudes s WHERE {condicion} GROUP BY 1
            """, argumentos.ToArray());
        double peso = totales.Sum(t => t.Peso);
        var distribucion = totales.Select(t => new PesoTerritorial(t.Id,
            t.Id switch
            {
                null => "Históricas sin territorio confirmado",
                "" => "Sin distrito municipal indicado",
                _ => catalogo.ObtenerPorId(t.Id)?.NombreVisible ?? "Territorio por revisar"
            }, t.Solicitudes, t.Peso, peso > 0 ? Math.Clamp(t.Peso / peso, 0, 1) : 0))
            .OrderByDescending(t => t.Peso).ThenBy(t => t.Nombre).ToArray();
        string nivel = territorio.Historicas ? "Registros históricos"
            : territorio.Distrito is not null ? "Distrito municipal"
            : porDistrito ? "Distritos municipales"
            : territorio.Municipio is not null ? "Municipio"
            : territorio.Provincia is not null ? "Municipios" : "Provincias y Distrito Nacional";

        var categorias = LeerCategorias(c, condicion, argumentos.ToArray());
        long unidades = categorias.Sum(t => t.Unidades);
        var indicadores = new IndicadoresAmbientales(totales.Sum(t => t.Solicitudes), totales.Sum(t => t.Pendientes),
            peso, categorias.Sum(t => t.Registros), unidades);
        var jornadas = LeerTotalesJornadas(c, territorio, condicion, argumentos.ToArray());

        var umbrales = JornadaService.LeerUmbrales(c);
        var elegibles = JornadaService.LeerGruposElegibles(c, territorio, umbrales);
        // En un distrito solo los totales de solicitudes son parciales. La alerta y sus umbrales son municipales.
        var grupos = territorio.Distrito is null || totales.Count == 0 ? elegibles
            : JornadaService.LeerGruposElegibles(c, territorio with { Distrito = null }, umbrales);
        var alertas = grupos.Select(g => new ZonaAmbiental(g))
            .Where(g => g.Nivel != NivelAlertaZona.SinAlerta)
            .OrderByDescending(g => g.Nivel).ThenByDescending(g => g.Avance).ThenBy(g => g.Zona).ToArray();

        return new PanelAmbiental(indicadores, jornadas, umbrales, nivel, distribucion, alertas, categorias,
            totales.Sum(t => t.Historicas), totales.Sum(t => t.SinPunto), totales.Sum(t => t.PorCompletar),
            elegibles.Sum(g => g.Cantidad), elegibles.Sum(g => g.Peso),
            grupos.Count(g => g.MunicipioId is not null && g.AlcanzaUmbral));
    }

    private static IReadOnlyList<CategoriaAmbiental> LeerCategorias(SQLiteConnection c, string condicion, object[] argumentos)
    {
        var categorias = c.Query<CategoriaAmbiental>($"""
            SELECT trim(r.Categoria) AS Categoria, COUNT(*) AS Registros, SUM(r.Cantidad) AS Unidades, SUM(r.PesoEstimado) AS Peso
            FROM Solicitudes s JOIN Residuos r ON r.SolicitudId = s.Id
            WHERE {condicion} GROUP BY trim(r.Categoria) COLLATE NOCASE
            """, argumentos).GroupBy(t => t.Categoria, StringComparer.OrdinalIgnoreCase)
            .Select(g => new CategoriaAmbiental
            {
                Categoria = g.Key,
                Registros = g.Sum(t => t.Registros),
                Unidades = g.Sum(t => t.Unidades),
                Peso = g.Sum(t => t.Peso)
            }).ToArray();
        long unidades = categorias.Sum(t => t.Unidades);
        foreach (var categoria in categorias)
        {
            categoria.Categoria = categoria.Categoria.Length == 0 ? "Sin categoría" : categoria.Categoria;
            categoria.ProporcionEquipos = unidades > 0 ? (double)categoria.Unidades / unidades : 0;
        }
        return categorias.OrderByDescending(t => t.Unidades).ThenBy(t => t.Categoria).ToArray();
    }

    private static ResumenJornadasAmbiental LeerTotalesJornadas(SQLiteConnection c, AmbitoTerritorial territorio,
        string condicionSolicitudes, object[] argumentosSolicitudes)
    {
        var argumentos = new List<object> { JornadaRecoleccion.Programada, JornadaRecoleccion.Cancelada };
        string condicion = (territorio with { Distrito = null }).Condicion("j", argumentos);
        if (territorio.Distrito is not null)
        {
            condicion += $"""
                 AND EXISTS (SELECT 1 FROM JornadaSolicitudes js JOIN Solicitudes s ON s.Id = js.SolicitudId
                             WHERE js.JornadaId = j.Id AND {condicionSolicitudes})
                """;
            argumentos.AddRange(argumentosSolicitudes);
        }
        var jornadas = c.Query<ResumenJornadasAmbiental>($"""
            SELECT COUNT(CASE WHEN j.Estado = ? THEN 1 END) AS Programadas,
                   COUNT(CASE WHEN j.Estado = ? THEN 1 END) AS Canceladas,
                   COUNT(CASE WHEN j.Estado = 'En curso' THEN 1 END) AS EnCurso,
                   COUNT(CASE WHEN j.Estado = 'Finalizada' THEN 1 END) AS Finalizadas
            FROM JornadasOperativas j WHERE {condicion}
            """, argumentos.ToArray()).Single();
        jornadas.SolicitudesAsignadas = c.ExecuteScalar<int>($"""
            SELECT COUNT(*) FROM JornadaSolicitudes js JOIN Solicitudes s ON s.Id = js.SolicitudId
            JOIN JornadasOperativas j ON j.Id=js.JornadaId
            WHERE js.Activa = 1 AND j.Estado IN ('Programada','En curso') AND {condicionSolicitudes}
            """, argumentosSolicitudes);
        var resultados = c.Query<ResumenJornadasAmbiental>($"""
            SELECT COUNT(*) AS Intentos,
                   COUNT(CASE WHEN i.Tipo='Recogida' THEN 1 END) AS Recogidas,
                   COUNT(CASE WHEN i.Tipo='Incidencia' THEN 1 END) AS Incidencias,
                   COUNT(CASE WHEN i.Estado='Recogida pendiente de confirmación' THEN 1 END) AS PorConfirmar,
                   COUNT(DISTINCT CASE WHEN i.Respuesta='Confirmacion' THEN p.SolicitudId END) AS Confirmadas,
                   COUNT(CASE WHEN i.Tipo='Incidencia' AND i.Resolucion IS NULL THEN 1 END) AS IncidenciasPendientes,
                   COUNT(CASE WHEN i.Tipo='Incidencia' AND i.Resolucion IS NOT NULL THEN 1 END) AS IncidenciasResueltas,
                   COUNT(CASE WHEN i.Respuesta='Inconformidad' THEN 1 END) AS Inconformidades,
                   COUNT(DISTINCT CASE WHEN i.Resolucion='Reprogramar' AND EXISTS (
                       SELECT 1 FROM JornadaSolicitudes n WHERE n.SolicitudId=p.SolicitudId AND n.JornadaId>p.JornadaId
                   ) THEN p.SolicitudId END) AS Reprogramadas
            FROM EjecucionJornadas e JOIN JornadaSolicitudes p ON p.JornadaId=e.JornadaId
            JOIN Solicitudes s ON s.Id=p.SolicitudId
            LEFT JOIN SeguimientoIntentos i ON i.JornadaId=p.JornadaId AND i.SolicitudId=p.SolicitudId
            WHERE {condicionSolicitudes}
            """, argumentosSolicitudes).Single();
        jornadas.Recogidas = resultados.Recogidas;
        jornadas.Incidencias = resultados.Incidencias;
        jornadas.Intentos = resultados.Intentos;
        jornadas.PorConfirmar = resultados.PorConfirmar;
        jornadas.Confirmadas = resultados.Confirmadas;
        jornadas.IncidenciasPendientes = resultados.IncidenciasPendientes;
        jornadas.IncidenciasResueltas = resultados.IncidenciasResueltas;
        jornadas.Inconformidades = resultados.Inconformidades;
        jornadas.Reprogramadas = resultados.Reprogramadas;
        return jornadas;
    }

    private sealed class TotalTerritorial
    {
        public string? Id { get; set; }
        public int Solicitudes { get; set; }
        public int Pendientes { get; set; }
        public double Peso { get; set; }
        public int Historicas { get; set; }
        public int SinPunto { get; set; }
        public int PorCompletar { get; set; }
    }
}
