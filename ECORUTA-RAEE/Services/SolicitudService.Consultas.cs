using ECORUTA_RAEE.Models;
using SQLite;
using SQLitePCL;

namespace ECORUTA_RAEE.Services;

public partial class SolicitudService
{
    private const string CamposResumen = """
        s.Id, s.CodigoSolicitud, s.FechaRegistro, s.Zona, s.SectorOtraZona,
        s.MunicipioTerritorialId, s.DistritoMunicipalId, s.SectorLocalidad,
        s.DireccionReferencia, s.Latitud, s.Longitud, s.Estado, s.PesoTotalEstimado
        """;
    private const string OrigenConFecha = """
        FROM Solicitudes s
        LEFT JOIN JornadaSolicitudes js ON js.SolicitudId = s.Id AND js.Activa = 1
        LEFT JOIN JornadasOperativas j ON j.Id = COALESCE(js.JornadaId, (
            SELECT rr.JornadaId FROM ResultadosParada rr WHERE rr.SolicitudId=s.Id ORDER BY rr.JornadaId DESC LIMIT 1
        ))
        LEFT JOIN SeguimientoIntentos r ON r.JornadaId = j.Id AND r.SolicitudId = s.Id
        """;
    private const string EstadoCampo = """
        COALESCE(r.Estado, CASE j.Estado WHEN 'En curso' THEN 'En recolección' ELSE j.Estado END)
        """;
    private const string OrdenPagina = "ORDER BY s.FechaRegistro DESC, s.Id DESC LIMIT ? OFFSET ?";
    private const string TieneTelefono = "length(trim(COALESCE(s.TelefonoContacto, ''))) > 0";

    internal async Task<PaginaSolicitudes<SolicitudGestion>> ObtenerPaginaGestionAsync(
        int pagina, string busqueda = "", FiltroGestion filtro = FiltroGestion.Todas, CancellationToken cancelar = default,
        AmbitoTerritorial territorio = default)
    {
        Autenticacion.Instancia.Exigir(RolUsuario.Gestor);
        return await LeerConsistenteAsync(c => LeerPaginaGestion(c, pagina, busqueda, filtro, territorio), cancelar);
    }

    internal async Task<PaginaSolicitudes<ResumenSolicitudCiudadana>> ObtenerPaginaCiudadanaAsync(
        int pagina, string busqueda = "", CancellationToken cancelar = default, AmbitoTerritorial territorio = default)
    {
        var ciudadano = Autenticacion.Instancia.Exigir(RolUsuario.Ciudadano);
        return await LeerConsistenteAsync(c =>
        {
            if (!SeguimientoRecogidaService.ActorVigente(c, ciudadano))
                throw new UnauthorizedAccessException();
            return LeerPaginaCiudadana(c, ciudadano.Id, pagina, busqueda, territorio);
        }, cancelar);
    }

    internal async Task<PortadaSolicitudesCiudadanas> ObtenerPortadaCiudadanaAsync()
    {
        var ciudadano = Autenticacion.Instancia.Exigir(RolUsuario.Ciudadano);
        return await LeerConsistenteAsync(c =>
        {
            if (!SeguimientoRecogidaService.ActorVigente(c, ciudadano))
                throw new UnauthorizedAccessException();
            return LeerPortadaCiudadana(c, ciudadano.Id);
        }, default);
    }

    internal async Task<IReadOnlyList<SolicitudCiudadana>> ObtenerVistaCiudadanaAsync(int id)
    {
        var actor = Autenticacion.Instancia.Exigir(RolUsuario.Ciudadano, RolUsuario.Gestor);
        return await LeerConsistenteAsync<IReadOnlyList<SolicitudCiudadana>>(c =>
        {
            if (!SeguimientoRecogidaService.ActorVigente(c, actor))
                throw new UnauthorizedAccessException();
            var propietario = Propietario(actor);
            const string detalle = $"SELECT s.*, j.Id AS JornadaId, j.FechaProgramada, u.Nombre AS RecolectorResponsable, {EstadoCampo} AS EstadoCampo, r.FechaUtc AS FechaResultadoUtc {OrigenConFecha} " +
                "LEFT JOIN RecolectorJornadaVigente a ON a.JornadaId = j.Id LEFT JOIN Usuarios u ON u.Id = COALESCE(r.RecolectorId,a.RecolectorId)";
            var fila = propietario.HasValue
                ? c.Query<FilaCiudadana>($"{detalle} WHERE s.Id = ? AND s.UsuarioId = ?",
                    id, propietario.Value).SingleOrDefault()
                : c.Query<FilaCiudadana>($"{detalle} WHERE s.Id = ?",
                    id).SingleOrDefault();
            return fila is null ? [] : [new SolicitudCiudadana(fila, LeerEquipos(c, id), fila.FechaProgramada, fila.RecolectorResponsable)
                {
                    EstadoCampo = fila.EstadoCampo, FechaResultadoUtc = fila.FechaResultadoUtc,
                    JornadaParaResponder = propietario.HasValue && fila.EstadoCampo == "Recogida pendiente de confirmación" ? fila.JornadaId : null,
                    Intentos = SeguimientoRecogidaService.LeerIntentos(c, id)
                }];
        }, default);
    }

    private async Task<T> LeerConsistenteAsync<T>(Func<SQLiteConnection, T> leer, CancellationToken cancelar)
    {
        cancelar.ThrowIfCancellationRequested();
        await ServicioTerritorial.Instancia.CargarAsync().WaitAsync(cancelar).ConfigureAwait(false);
        var db = await Database.GetConnectionAsync().ConfigureAwait(false);
        T resultado = default!;
        await db.RunInTransactionAsync(c =>
        {
            cancelar.ThrowIfCancellationRequested();
            resultado = leer(c);
        }).ConfigureAwait(false);
        cancelar.ThrowIfCancellationRequested();
        return resultado;
    }

    internal static PaginaSolicitudes<SolicitudGestion> LeerPaginaGestion(SQLiteConnection c,
        int pagina, string busqueda, FiltroGestion filtro, AmbitoTerritorial territorio = default)
    {
        string termino = CatalogoTerritorial.NormalizarNombre(busqueda);
        bool filtrar = termino.Length != 0 || filtro != FiltroGestion.Todas;
        var argumentos = new List<object>();
        string condicion = territorio.Condicion("s", argumentos);
        string donde = $"WHERE {condicion}";
        if (filtrar)
        {
            donde += $"""
             AND ecoruta_filtrar(s.CodigoSolicitud, s.Zona, s.SectorOtraZona, s.DireccionReferencia,
                s.Estado, s.Latitud, s.Longitud, js.JornadaId IS NOT NULL,
                ({TieneTelefono}), s.MunicipioTerritorialId, s.DistritoMunicipalId, s.SectorLocalidad, ?, ?, {EstadoCampo})
            """;
            argumentos.Add((int)filtro);
            argumentos.Add(termino);
        }
        int total = filtrar
            ? c.ExecuteScalar<int>($"SELECT COUNT(*) {OrigenConFecha} {donde}", argumentos.ToArray())
            : c.ExecuteScalar<int>($"SELECT COUNT(*) FROM Solicitudes s {donde}", argumentos.ToArray());
        var datos = PaginaSolicitudes<SolicitudGestion>.Preparar(total, pagina);
        if (total == 0)
            return datos;

        var filas = c.Query<SolicitudGestion>($"""
            SELECT {CamposResumen}, j.FechaProgramada, ({TieneTelefono}) AS TieneTelefono, {EstadoCampo} AS EstadoCampo,
                   js.JornadaId IS NOT NULL AS ReservaVigente,
                   EXISTS(SELECT 1 FROM JornadaSolicitudes p JOIN EjecucionJornadas e ON e.JornadaId=p.JornadaId
                          WHERE p.SolicitudId=s.Id) AS ProtegidaPorHistorial
            {OrigenConFecha} {donde} {OrdenPagina}
            """, [.. argumentos, datos.Tamano, datos.Desplazamiento]);
        var equipos = LeerTotalesEquipos(c, filas);
        foreach (var fila in filas)
        {
            fila.EnJornadaActiva = fila.ReservaVigente;
            var totales = equipos.GetValueOrDefault(fila.Id);
            fila.Unidades = totales?.Unidades ?? 0;
            fila.RegistrosEquipos = totales?.Registros ?? 0;
        }
        return datos with { Registros = filas };
    }

    internal static PaginaSolicitudes<ResumenSolicitudCiudadana> LeerPaginaCiudadana(SQLiteConnection c,
        int propietario, int pagina, string busqueda, AmbitoTerritorial territorio = default)
    {
        string termino = CatalogoTerritorial.NormalizarNombre(busqueda);
        var argumentos = new List<object> { propietario };
        string donde = $"WHERE s.UsuarioId = ? AND {territorio.Condicion("s", argumentos)}";
        if (termino.Length != 0)
        {
            donde += """
                 AND ecoruta_buscar(s.CodigoSolicitud, s.Zona, s.SectorOtraZona, s.DireccionReferencia,
                    s.MunicipioTerritorialId, s.DistritoMunicipalId, s.SectorLocalidad, ?)
                """;
            argumentos.Add(termino);
        }
        int total = c.ExecuteScalar<int>($"SELECT COUNT(*) FROM Solicitudes s {donde}", argumentos.ToArray());
        var datos = PaginaSolicitudes<ResumenSolicitudCiudadana>.Preparar(total, pagina);
        return total == 0 ? datos : datos with
        {
            Registros = LeerResumenesCiudadanos(c, donde, argumentos.ToArray(), datos.Tamano, datos.Desplazamiento)
        };
    }

    internal static PortadaSolicitudesCiudadanas LeerPortadaCiudadana(SQLiteConnection c, int propietario)
    {
        const string donde = "WHERE s.UsuarioId = ?";
        string porCompletar = $"""
            s.Estado = 'Pendiente' AND (j.Estado IS NULL OR j.Estado = 'Programada') AND
            (NOT ({JornadaService.PuntoValidoSql}) OR (j.FechaProgramada IS NULL AND s.MunicipioTerritorialId IS NULL))
            """;
        var total = c.Query<TotalesPortada>($"""
            SELECT COUNT(*) AS Total, COALESCE(SUM(s.PesoTotalEstimado), 0) AS Peso,
                   -- Estado registrado: una solicitud aún puede persistir Pendiente mientras está programada.
                   COUNT(CASE WHEN s.Estado='Pendiente' THEN 1 END) AS Pendientes,
                   COUNT(CASE WHEN j.Estado = 'Programada' THEN 1 END) AS Programadas,
                   COUNT(CASE WHEN r.Estado='Recogida pendiente de confirmación' THEN 1 END) AS Recogidas,
                   COUNT(CASE WHEN r.Estado='Incidencia' THEN 1 END) AS Incidencias,
                   COUNT(CASE WHEN r.Estado='En revisión' THEN 1 END) AS EnRevision,
                   COUNT(CASE WHEN r.Estado='Completada' THEN 1 END) AS Completadas,
                   COUNT(CASE WHEN j.Estado='En curso' AND r.Tipo IS NULL THEN 1 END) AS EnRecoleccion,
                   COUNT(CASE WHEN {porCompletar} THEN 1 END) AS PorCompletar
            {OrigenConFecha} {donde}
            """, propietario).Single();
        var proxima = total.Programadas == 0 ? null
            : LeerResumenesCiudadanos(c, $"{donde} AND j.Estado='Programada' AND j.FechaProgramada >= ?", [propietario, DateTime.Today], 1, 0,
                orden: "ORDER BY j.FechaProgramada, s.Id LIMIT ? OFFSET ?").FirstOrDefault();
        return new(total.Total, total.Peso, total.Pendientes, total.Programadas, total.PorCompletar,
            total.Total == 0 ? [] : LeerResumenesCiudadanos(c, donde, [propietario], 3, 0),
            total.PorCompletar == 0 ? [] : LeerResumenesCiudadanos(c, $"{donde} AND ({porCompletar})", [propietario], 3, 0),
            proxima)
        {
            Recogidas = total.Recogidas, Incidencias = total.Incidencias, EnRecoleccion = total.EnRecoleccion,
            EnRevision = total.EnRevision, Completadas = total.Completadas,
            PorConfirmar = total.Recogidas == 0 ? [] : LeerResumenesCiudadanos(c,
                $"{donde} AND r.Estado='Recogida pendiente de confirmación'", [propietario], 3, 0)
        };
    }

    private static IReadOnlyList<ResumenSolicitudCiudadana> LeerResumenesCiudadanos(SQLiteConnection c,
        string donde, object[] argumentos, int limite, long desplazamiento, string orden = OrdenPagina)
    {
        var filas = c.Query<FilaCiudadana>($"SELECT {CamposResumen}, j.FechaProgramada, {EstadoCampo} AS EstadoCampo, r.FechaUtc AS FechaResultadoUtc {OrigenConFecha} {donde} {orden}",
            [.. argumentos, limite, desplazamiento]);
        var equipos = LeerTotalesEquipos(c, filas);
        return filas.Select(fila =>
        {
            var total = equipos.GetValueOrDefault(fila.Id);
            return new ResumenSolicitudCiudadana(fila, total?.Registros ?? 0, total?.Unidades ?? 0, fila.FechaProgramada)
                { EstadoCampo = fila.EstadoCampo, FechaResultadoUtc = fila.FechaResultadoUtc };
        }).ToArray();
    }

    private static Dictionary<int, TotalesEquipos> LeerTotalesEquipos(SQLiteConnection c, IReadOnlyList<SolicitudRecoleccion> filas)
    {
        if (filas.Count == 0)
            return [];
        string parametros = string.Join(",", Enumerable.Repeat("?", filas.Count));
        return c.Query<TotalesEquipos>($"""
            SELECT SolicitudId, COUNT(*) AS Registros, SUM(Cantidad) AS Unidades
            FROM Residuos WHERE SolicitudId IN ({parametros}) GROUP BY SolicitudId
            """, filas.Select(fila => (object)fila.Id).ToArray()).ToDictionary(total => total.SolicitudId);
    }

    internal static void RegistrarFiltrosSQLite(SQLiteConnection c)
    {
        // Las funciones comparten las reglas del modelo y la normalización Unicode del catálogo.
        void Registrar(string nombre, int argumentos, delegate_function_scalar filtro)
        {
            int resultado = raw.sqlite3_create_function(c.Handle, nombre, argumentos, raw.SQLITE_DETERMINISTIC, null!, filtro);
            if (resultado != raw.SQLITE_OK)
                throw new InvalidOperationException("No se pudieron configurar los filtros de solicitudes en SQLite.");
        }

        Registrar("ecoruta_buscar", 8, static (ctx, _, v) =>
            raw.sqlite3_result_int(ctx, CoincideTexto(Texto(v[7]), Texto(v[0]), Texto(v[3]),
                Texto(v[1]), Texto(v[2]), NombreUbicacion(v)) ? 1 : 0));
        Registrar("ecoruta_filtrar", 15, static (ctx, _, v) =>
        {
            var fila = new SolicitudGestion
            {
                CodigoSolicitud = Texto(v[0]), Zona = Texto(v[1]), SectorOtraZona = Texto(v[2]),
                DireccionReferencia = Texto(v[3]), Estado = Texto(v[4]), Latitud = Coordenada(v[5]), Longitud = Coordenada(v[6]),
                EnJornadaActiva = raw.sqlite3_value_int(v[7]) == 1, TieneTelefono = raw.sqlite3_value_int(v[8]) == 1,
                EstadoCampo = TextoOpcional(v[14]),
                MunicipioTerritorialId = TextoOpcional(v[9]), DistritoMunicipalId = TextoOpcional(v[10]), SectorLocalidad = TextoOpcional(v[11])
            };
            string termino = Texto(v[13]);
            bool coincide = fila.Coincide((FiltroGestion)raw.sqlite3_value_int(v[12])) &&
                (termino.Length == 0 || CoincideTexto(termino, fila.CodigoSolicitud, fila.ZonaHistorica,
                    fila.ZonaVisible, fila.DireccionReferencia,
                    fila.EstadoCampo is null ? fila.DisponibilidadOperativa : "", fila.EstadoGestion));
            raw.sqlite3_result_int(ctx, coincide ? 1 : 0);
        });
        Registrar("ecoruta_elegible", 7, static (ctx, _, v) =>
        {
            var solicitud = new SolicitudRecoleccion
            {
                Zona = Texto(v[0]), Estado = Texto(v[1]), Latitud = Coordenada(v[2]), Longitud = Coordenada(v[3]),
                MunicipioTerritorialId = TextoOpcional(v[4]), DistritoMunicipalId = TextoOpcional(v[5]), SectorLocalidad = TextoOpcional(v[6])
            };
            raw.sqlite3_result_int(ctx, ElegibilidadRecogida.EsElegible(solicitud) ? 1 : 0);
        });
        Registrar("ecoruta_provincia", 1, static (ctx, _, v) =>
        {
            var division = ServicioTerritorial.Instancia.CatalogoCargado?.ObtenerPorId(TextoOpcional(v[0]));
            if (division is { Tipo: TipoDivisionTerritorial.Municipio, PadreId: { } provincia })
                raw.sqlite3_result_text(ctx, provincia);
            else
                raw.sqlite3_result_null(ctx);
        });
    }

    private static string Texto(sqlite3_value valor) => raw.sqlite3_value_text(valor).utf8_to_string() ?? "";
    private static string? TextoOpcional(sqlite3_value valor) => raw.sqlite3_value_text(valor).utf8_to_string();

    private static string NombreUbicacion(IReadOnlyList<sqlite3_value> valores)
    {
        if (TextoOpcional(valores[4]) is { } municipio)
            return new DireccionTerritorial(municipio, TextoOpcional(valores[5]), TextoOpcional(valores[6]))
                .Formatear(ServicioTerritorial.Instancia.CatalogoCargado);
        return string.IsNullOrWhiteSpace(Texto(valores[2])) ? "" : $"{Texto(valores[1])} · {Texto(valores[2])}";
    }

    private static double? Coordenada(sqlite3_value valor) =>
        raw.sqlite3_value_type(valor) == raw.SQLITE_NULL ? null : raw.sqlite3_value_double(valor);

    private static bool CoincideTexto(string termino, params string[] campos) =>
        campos.Any(campo => CatalogoTerritorial.NormalizarNombre(campo).Contains(termino, StringComparison.Ordinal));

    private sealed class FilaCiudadana : SolicitudRecoleccion
    {
        public string? EstadoCampo { get; set; }
        public long? FechaResultadoUtc { get; set; }
        public string? RecolectorResponsable { get; set; }
        public int? JornadaId { get; set; }
        public DateTime? FechaProgramada { get; set; }
    }

    private sealed class TotalesEquipos
    {
        public int SolicitudId { get; set; }
        public int Registros { get; set; }
        public long Unidades { get; set; }
    }

    private sealed class TotalesPortada
    {
        public int Total { get; set; }
        public double Peso { get; set; }
        public int Pendientes { get; set; }
        public int Programadas { get; set; }
        public int Recogidas { get; set; }
        public int Incidencias { get; set; }
        public int EnRecoleccion { get; set; }
        public int PorCompletar { get; set; }
        public int EnRevision { get; set; }
        public int Completadas { get; set; }
    }
}
