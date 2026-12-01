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
        LEFT JOIN Jornadas j ON j.Id = js.JornadaId AND j.Estado = ?
        """;
    private const string OrdenPagina = "ORDER BY s.FechaRegistro DESC, s.Id DESC LIMIT ? OFFSET ?";
    private const string TieneTelefono = "length(trim(COALESCE(s.TelefonoContacto, ''))) > 0";

    internal async Task<PaginaSolicitudes<SolicitudGestion>> ObtenerPaginaGestionAsync(
        int pagina, string busqueda = "", FiltroGestion filtro = FiltroGestion.Todas, CancellationToken cancelar = default)
    {
        Autenticacion.Instancia.Exigir(RolUsuario.Gestor);
        return await LeerConsistenteAsync(c => LeerPaginaGestion(c, pagina, busqueda, filtro), cancelar);
    }

    internal async Task<PaginaSolicitudes<ResumenSolicitudCiudadana>> ObtenerPaginaCiudadanaAsync(
        int pagina, string busqueda = "", CancellationToken cancelar = default)
    {
        var ciudadano = Autenticacion.Instancia.Exigir(RolUsuario.Ciudadano);
        return await LeerConsistenteAsync(c => LeerPaginaCiudadana(c, ciudadano.Id, pagina, busqueda), cancelar);
    }

    internal async Task<PortadaSolicitudesCiudadanas> ObtenerPortadaCiudadanaAsync()
    {
        var ciudadano = Autenticacion.Instancia.Exigir(RolUsuario.Ciudadano);
        return await LeerConsistenteAsync(c => LeerPortadaCiudadana(c, ciudadano.Id), default);
    }

    internal async Task<IReadOnlyList<SolicitudCiudadana>> ObtenerVistaCiudadanaAsync(int id)
    {
        var actor = Autenticacion.Instancia.Exigir(RolUsuario.Ciudadano, RolUsuario.Gestor);
        return await LeerConsistenteAsync<IReadOnlyList<SolicitudCiudadana>>(c =>
        {
            var propietario = Propietario(actor);
            var fila = propietario.HasValue
                ? c.Query<FilaCiudadana>($"SELECT s.*, j.FechaProgramada {OrigenConFecha} WHERE s.Id = ? AND s.UsuarioId = ?",
                    JornadaRecoleccion.Programada, id, propietario.Value).SingleOrDefault()
                : c.Query<FilaCiudadana>($"SELECT s.*, j.FechaProgramada {OrigenConFecha} WHERE s.Id = ?",
                    JornadaRecoleccion.Programada, id).SingleOrDefault();
            return fila is null ? [] : [new SolicitudCiudadana(fila, LeerEquipos(c, id), fila.FechaProgramada)];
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
        int pagina, string busqueda, FiltroGestion filtro)
    {
        string termino = busqueda.Trim();
        bool filtrar = termino.Length != 0 || filtro != FiltroGestion.Todas;
        string donde = filtrar ? $"""
            WHERE ecoruta_filtrar(s.CodigoSolicitud, s.Zona, s.SectorOtraZona, s.DireccionReferencia,
                s.Estado, s.Latitud, s.Longitud, j.FechaProgramada IS NOT NULL,
                ({TieneTelefono}), s.MunicipioTerritorialId, s.DistritoMunicipalId, s.SectorLocalidad, ?, ?)
            """ : "";
        object[] argumentos = filtrar ? [JornadaRecoleccion.Programada, (int)filtro, termino] : [JornadaRecoleccion.Programada];
        int total = filtrar
            ? c.ExecuteScalar<int>($"SELECT COUNT(*) {OrigenConFecha} {donde}", argumentos)
            : c.ExecuteScalar<int>("SELECT COUNT(*) FROM Solicitudes");
        var datos = PaginaSolicitudes<SolicitudGestion>.Preparar(total, pagina);
        if (total == 0)
            return datos;

        var filas = c.Query<SolicitudGestion>($"""
            SELECT {CamposResumen}, j.FechaProgramada, ({TieneTelefono}) AS TieneTelefono
            {OrigenConFecha} {donde} {OrdenPagina}
            """, [.. argumentos, datos.Tamano, datos.Desplazamiento]);
        var equipos = LeerTotalesEquipos(c, filas);
        foreach (var fila in filas)
        {
            fila.EnJornadaActiva = fila.TieneFecha;
            fila.Unidades = equipos.GetValueOrDefault(fila.Id)?.Unidades ?? 0;
        }
        return datos with { Registros = filas };
    }

    internal static PaginaSolicitudes<ResumenSolicitudCiudadana> LeerPaginaCiudadana(SQLiteConnection c,
        int propietario, int pagina, string busqueda)
    {
        string termino = busqueda.Trim();
        string donde = "WHERE s.UsuarioId = ?";
        object[] argumentos = [propietario];
        if (termino.Length != 0)
        {
            donde += """
                 AND ecoruta_buscar(s.CodigoSolicitud, s.Zona, s.SectorOtraZona, s.DireccionReferencia,
                    s.MunicipioTerritorialId, s.DistritoMunicipalId, s.SectorLocalidad, ?)
                """;
            argumentos = [propietario, termino];
        }
        int total = c.ExecuteScalar<int>($"SELECT COUNT(*) FROM Solicitudes s {donde}", argumentos);
        var datos = PaginaSolicitudes<ResumenSolicitudCiudadana>.Preparar(total, pagina);
        return total == 0 ? datos : datos with
        {
            Registros = LeerResumenesCiudadanos(c, donde, argumentos, datos.Tamano, datos.Desplazamiento)
        };
    }

    internal static PortadaSolicitudesCiudadanas LeerPortadaCiudadana(SQLiteConnection c, int propietario)
    {
        const string donde = "WHERE s.UsuarioId = ?";
        var total = c.Query<TotalesPortada>(
            $"SELECT COUNT(*) AS Total, COALESCE(SUM(s.PesoTotalEstimado), 0) AS Peso FROM Solicitudes s {donde}",
            propietario).Single();
        return new(total.Total, total.Peso, total.Total == 0 ? []
            : LeerResumenesCiudadanos(c, donde, [propietario], 3, 0));
    }

    private static IReadOnlyList<ResumenSolicitudCiudadana> LeerResumenesCiudadanos(SQLiteConnection c,
        string donde, object[] argumentos, int limite, long desplazamiento)
    {
        var filas = c.Query<FilaCiudadana>($"SELECT {CamposResumen}, j.FechaProgramada {OrigenConFecha} {donde} {OrdenPagina}",
            [JornadaRecoleccion.Programada, .. argumentos, limite, desplazamiento]);
        var equipos = LeerTotalesEquipos(c, filas);
        return filas.Select(fila =>
        {
            var total = equipos.GetValueOrDefault(fila.Id);
            return new ResumenSolicitudCiudadana(fila, total?.Registros ?? 0, total?.Unidades ?? 0, fila.FechaProgramada);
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
        // NOCASE nativo solo cubre el alfabeto ASCII. Las callbacks mantienen el criterio
        // OrdinalIgnoreCase y las reglas del modelo dentro de la consulta, sin cargar el listado completo.
        void Registrar(string nombre, int argumentos, delegate_function_scalar filtro)
        {
            int resultado = raw.sqlite3_create_function(c.Handle, nombre, argumentos, raw.SQLITE_DETERMINISTIC, null!, filtro);
            if (resultado != raw.SQLITE_OK)
                throw new InvalidOperationException("No se pudieron configurar los filtros de solicitudes en SQLite.");
        }

        Registrar("ecoruta_buscar", 8, static (ctx, _, v) =>
            raw.sqlite3_result_int(ctx, CoincideTexto(Texto(v[0]), NombreUbicacion(v, 4, 1, 2), Texto(v[3]), Texto(v[7])) ? 1 : 0));
        Registrar("ecoruta_filtrar", 14, static (ctx, _, v) =>
        {
            var fila = new SolicitudGestion
            {
                CodigoSolicitud = Texto(v[0]), Zona = Texto(v[1]), SectorOtraZona = Texto(v[2]),
                DireccionReferencia = Texto(v[3]), Estado = Texto(v[4]), Latitud = Coordenada(v[5]), Longitud = Coordenada(v[6]),
                EnJornadaActiva = raw.sqlite3_value_int(v[7]) == 1, TieneTelefono = raw.sqlite3_value_int(v[8]) == 1,
                MunicipioTerritorialId = TextoOpcional(v[9]), DistritoMunicipalId = TextoOpcional(v[10]), SectorLocalidad = TextoOpcional(v[11])
            };
            string termino = Texto(v[13]);
            bool coincide = fila.Coincide((FiltroGestion)raw.sqlite3_value_int(v[12])) &&
                (termino.Length == 0 || CoincideTexto(fila.CodigoSolicitud, fila.ZonaVisible,
                    fila.DireccionReferencia, termino) || fila.DisponibilidadOperativa.Contains(termino, StringComparison.OrdinalIgnoreCase));
            raw.sqlite3_result_int(ctx, coincide ? 1 : 0);
        });
    }

    private static string Texto(sqlite3_value valor) => raw.sqlite3_value_text(valor).utf8_to_string() ?? "";
    private static string? TextoOpcional(sqlite3_value valor) => raw.sqlite3_value_text(valor).utf8_to_string();

    private static string NombreUbicacion(IReadOnlyList<sqlite3_value> valores, int territorio, int zona, int sector)
    {
        if (TextoOpcional(valores[territorio]) is { } municipio)
            return new DireccionTerritorial(municipio, TextoOpcional(valores[territorio + 1]), TextoOpcional(valores[territorio + 2]))
                .Formatear(ServicioTerritorial.Instancia.CatalogoCargado);
        string etiqueta = Texto(valores[zona]);
        string detalle = Texto(valores[sector]);
        return string.IsNullOrWhiteSpace(detalle) ? etiqueta : $"{etiqueta} · {detalle}";
    }

    private static double? Coordenada(sqlite3_value valor) =>
        raw.sqlite3_value_type(valor) == raw.SQLITE_NULL ? null : raw.sqlite3_value_double(valor);

    private static bool CoincideTexto(string codigo, string lugar, string direccion, string termino) =>
        codigo.Contains(termino, StringComparison.OrdinalIgnoreCase) ||
        lugar.Contains(termino, StringComparison.OrdinalIgnoreCase) ||
        direccion.Contains(termino, StringComparison.OrdinalIgnoreCase);

    private sealed class FilaCiudadana : SolicitudRecoleccion
    {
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
    }
}
