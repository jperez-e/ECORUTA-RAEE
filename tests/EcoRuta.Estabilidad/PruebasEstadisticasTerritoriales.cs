using System.Diagnostics;
using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;
using ECORUTA_RAEE.ViewModels;
using SQLite;

internal static class PruebasEstadisticasTerritoriales
{
    private static readonly AmbitoTerritorial Azua = new("p-02");
    private static readonly AmbitoTerritorial PadreLasCasas = new("p-02", "m-0204");
    private static readonly AmbitoTerritorial LagunasAzua = PadreLasCasas with { Distrito = "dm-020402" };
    private static readonly AmbitoTerritorial LagunasEspaillat = new("p-09", "m-0901", "dm-090105");

    internal static async Task EjecutarAsync(bool medir)
    {
        string ruta = Path.Combine(Microsoft.Maui.Storage.FileSystem.AppDataDirectory, $"estadisticas-{Guid.NewGuid():N}.db3");
        var db = await new EcoRutaDatabase(ruta).GetConnectionAsync();
        try
        {
            await db.RunInTransactionAsync(c =>
            {
                Sembrar(c);
                Verificar(c);
            });
        }
        finally { await db.CloseAsync(); }
        try
        {
            db = await new EcoRutaDatabase(ruta).GetConnectionAsync();
            await db.RunInTransactionAsync(c =>
            {
                Comprobar(c.ExecuteScalar<int>("PRAGMA user_version") == 10 &&
                    EstadisticasAmbientalesService.LeerPanel(c, LagunasAzua).Indicadores.Solicitudes == 12,
                    "La reapertura en v10 conserva datos y filtros.");
                if (medir)
                    Medir(c);
            });
        }
        finally { await db.CloseAsync(); }
        File.Delete(ruta);
    }

    private static void Sembrar(SQLiteConnection c)
    {
        for (int i = 1; i <= 2; i++)
            c.Insert(new Usuario
            {
                Nombre = $"Cuenta ficticia {i}", Correo = $"filtro{i}@example.invalid", Rol = "Ciudadano",
                Hash = new byte[32], Salt = new byte[24], Iteraciones = 600_000, VersionDerivacion = 1,
                Activo = true, FechaCreacion = DateTime.Today
            });
        for (int i = 1; i <= 23; i++)
            Insertar(c, i, i == 23 ? 2 : 1, 10, "m-0204", i % 2 == 1 ? "dm-020402" : null, punto: i != 2);
        Insertar(c, 24, 2, 55, "m-0901", "dm-090105");
        Insertar(c, 25, 1, 7, "m-0101", punto: false);
        Insertar(c, 26, 1, 5, zona: "Pantoja");
        Insertar(c, 27, 1, 6, zona: "Otra zona", punto: false);
        c.Insert(new ResiduoElectronico { SolicitudId = 1, Categoria = "Monitor", Descripcion = "Ficha A", Cantidad = 2, PesoEstimado = 4 });
        c.Insert(new ResiduoElectronico { SolicitudId = 1, Categoria = "Computadora", Descripcion = "Ficha B", Cantidad = 3, PesoEstimado = 6 });
        c.Insert(new ResiduoElectronico { SolicitudId = 24, Categoria = "Monitor", Descripcion = "Ficha C", Cantidad = 4, PesoEstimado = 55 });

        var jornada = CrearJornada(c, "m-0204");
        foreach (int id in new[] { 1, 4 })
            c.Execute("INSERT INTO JornadaSolicitudes (JornadaId, SolicitudId) VALUES (?,?)", jornada.Id, id);
        var cancelada = CrearJornada(c, "m-0901");
        c.Execute("INSERT INTO JornadaSolicitudes (JornadaId, SolicitudId) VALUES (?,24)", cancelada.Id);
        c.Execute("UPDATE Jornadas SET Estado='Cancelada' WHERE Id=?", cancelada.Id);
    }

    private static JornadaRecoleccion CrearJornada(SQLiteConnection c, string municipio)
    {
        var jornada = new JornadaRecoleccion { MunicipioTerritorialId = municipio, Zona = "Jornada de prueba",
            FechaCreacion = DateTime.Today, FechaProgramada = DateTime.Today.AddDays(1) };
        c.Insert(jornada);
        return jornada;
    }

    private static void Insertar(SQLiteConnection c, int id, int owner, double peso, string? municipio = null,
        string? distrito = null, string zona = "", bool punto = true) => c.Insert(new SolicitudRecoleccion
    {
        UsuarioId = owner, CodigoSolicitud = $"SOL-{id:0000}", FechaRegistro = new DateTime(2026, 1, 1),
        MunicipioTerritorialId = municipio, DistritoMunicipalId = distrito, Zona = zona,
        SectorLocalidad = municipio is null ? null : "Sector Niño", SectorOtraZona = zona == "Otra zona" ? "Rincón" : null,
        DireccionReferencia = "Águila %_", PesoTotalEstimado = peso,
        Latitud = punto ? 18.5 + id * 0.00001 : null, Longitud = punto ? -70 : null
    });

    private static void Verificar(SQLiteConnection c)
    {
        var grupo = SolicitudService.LeerPaginaGestion(c, 2, "PADRE LAS CASAS", FiltroGestion.Todas, Azua);
        Comprobar(grupo is { Numero: 2, Total: 23 } && grupo.Registros.Select(r => r.Id).SequenceEqual([3, 2, 1]),
            "Se cuenta antes de paginar por provincia y se mantiene el desempate por ID.");
        var primerCiudadano = SolicitudService.LeerPaginaCiudadana(c, 1, 1, "sector nino", PadreLasCasas);
        Comprobar(primerCiudadano is { Total: 22 } && primerCiudadano.Registros.Count == 20 &&
            primerCiudadano.Registros.All(r => r.Solicitud.Id != 23) &&
            SolicitudService.LeerPaginaCiudadana(c, 2, 1, "aguila %_", PadreLasCasas).Total == 1,
            "El propietario se aplica en SQLite y la búsqueda ignora acentos.");
        Comprobar(SolicitudService.LeerPaginaGestion(c, 1, "Las Lagunas", FiltroGestion.Todas).Total == 13 &&
            SolicitudService.LeerPaginaGestion(c, 1, "las lagunas", FiltroGestion.Programadas, LagunasAzua).Total == 1 &&
            SolicitudService.LeerPaginaGestion(c, 1, "Las Lagunas", FiltroGestion.Disponibles, LagunasEspaillat).Total == 1 &&
            SolicitudService.LeerPaginaGestion(c, 1, "", FiltroGestion.SinUbicacion, PadreLasCasas).Total == 1,
            "Los distritos homónimos se distinguen por sus IDs y se combinan con los estados.");
        Comprobar(SolicitudService.LeerPaginaGestion(c, 1, "distrito nacional", FiltroGestion.Todas, new("dn-01")).Total == 1 &&
            SolicitudService.LeerPaginaGestion(c, 1, "rincon", FiltroGestion.OtraZona, new(Historicas: true)).Total == 1 &&
            SolicitudService.LeerPaginaCiudadana(c, 1, 1, "pantoja", territorio: new(Historicas: true)).Total == 1 &&
            SolicitudService.LeerPaginaGestion(c, 1, "", FiltroGestion.Todas, PadreLasCasas with { Distrito = "dm-090105" }).Total == 0,
            "Distrito Nacional, etiquetas históricas y selecciones incompatibles tienen alcances distintos.");

        var catalogo = ServicioTerritorial.Instancia.CatalogoCargado!;
        var filtros = new FiltrosTerritorialesViewModel();
        filtros.Cargar(catalogo);
        filtros.Provincia = filtros.Provincias.Single(p => p.Id == "p-02");
        filtros.Municipio = filtros.Municipios.Single(m => m.Id == "m-0204");
        filtros.Distrito = filtros.Distritos.Single(d => d.Id == "dm-020402");
        Comprobar(filtros.Ambito == LagunasAzua, "El selector guarda identificadores de los tres niveles.");
        filtros.Municipio = filtros.Municipios.First(m => m.Id != "m-0204" && m.Id is not null);
        Comprobar(filtros.Ambito.Distrito is null, "Cambiar municipio limpia el distrito.");
        filtros.Provincia = filtros.Provincias.Single(p => p.Id == "dn-01");
        Comprobar(filtros.Ambito == new AmbitoTerritorial("dn-01") &&
            !filtros.MostrarMunicipios && !filtros.MostrarDistritos, "Distrito Nacional cubre su equivalente municipal sin otro selector.");
        filtros.Restablecer();
        Comprobar(filtros.Ambito == default, "Restablecer incluye todos los territorios.");
        filtros.Explorar("p-02");
        filtros.Explorar("m-0204");
        filtros.Explorar("dm-090105");
        Comprobar(filtros.Ambito == PadreLasCasas && !filtros.PuedeExplorar(""),
            "La exploración rechaza distritos de otro municipio y el grupo sin distrito.");
        filtros.Explorar("dm-020402");
        Comprobar(filtros.Ambito == LagunasAzua, "La exploración aplica el distrito válido.");
        filtros.Subir();
        Comprobar(filtros.Ambito == PadreLasCasas, "Subir conserva el municipio.");
        filtros.Restablecer();
        filtros.Explorar(null);
        Comprobar(filtros.Ambito.Historicas, "La agrupación histórica usa el filtro aprobado.");

        var portadaA = SolicitudService.LeerPortadaCiudadana(c, 1);
        var portadaB = SolicitudService.LeerPortadaCiudadana(c, 2);
        Comprobar(portadaA is { Total: 25, Pendientes: 25, Programadas: 2, PorCompletar: 4, Proxima.Solicitud.Id: 1 } &&
            portadaA.RequierenAtencion.Select(r => r.Solicitud.Id).SequenceEqual([27, 26, 25]) &&
            portadaB is { Total: 2, Pendientes: 2, Programadas: 0, PorCompletar: 0, Proxima: null },
            "Cada portada usa su propietario, cuenta la atención más allá de las recientes y excluye jornadas canceladas de la próxima recogida.");

        var global = EstadisticasAmbientalesService.LeerPanel(c, default);
        var azua = EstadisticasAmbientalesService.LeerPanel(c, Azua);
        var municipio = EstadisticasAmbientalesService.LeerPanel(c, PadreLasCasas);
        var distrito = EstadisticasAmbientalesService.LeerPanel(c, LagunasAzua);
        var historicas = EstadisticasAmbientalesService.LeerPanel(c, new(Historicas: true));
        var vacio = EstadisticasAmbientalesService.LeerPanel(c, new("p-32", "m-3202"));
        var distritoNacional = EstadisticasAmbientalesService.LeerPanel(c, new("dn-01"));
        var jornada = JornadaService.LeerDisponibilidad(c);
        var porUnidades = ComposicionAmbiental.Crear(global.Categorias, porPeso: false);
        var porPeso = ComposicionAmbiental.Crear(global.Categorias, porPeso: true);
        Comprobar(porUnidades.Total == 9 &&
            Math.Abs(porUnidades.Porciones.Sum(p => p.Proporcion) - 1) < 1e-9 &&
            porPeso.Total == global.Categorias.Sum(c => c.Peso) && porPeso.Total < global.Indicadores.PesoVigente,
            "El gráfico usa los equipos asociados y deja el peso histórico sin equipos en el total de solicitudes.");
        var sinPeso = ComposicionAmbiental.Crear([new() { Categoria = "Monitor", Unidades = 3 }], porPeso: true);
        Comprobar(sinPeso.Total == 0 && sinPeso.Porciones.Single().Proporcion == 0 &&
            ComposicionAmbiental.Crear([], porPeso: false) is { Total: 0, Porciones.Count: 0 },
            "Las categorías sin peso y los ámbitos vacíos no generan proporciones inválidas.");
        Comprobar(global.Indicadores is { Solicitudes: 27, Pendientes: 27, PesoVigente: 303, RegistrosResiduos: 3, UnidadesEquipos: 9 } &&
            global is { CantidadElegible: 22, PesoElegible: 260, SinCoordenadas: 3, HistoricasPendientes: 2, MunicipiosDisponibles: 2 } &&
            global.CantidadElegible == jornada.Zonas.Sum(g => g.Cantidad) &&
            global.PesoElegible == jornada.Zonas.Sum(g => g.Peso) &&
            global.Distribucion.Count == 4, "Los indicadores globales coinciden con SQLite y Jornadas.");
        foreach (var panel in new[] { global, azua, municipio, distrito, historicas, vacio })
            Comprobar(panel.Distribucion.Sum(g => g.Solicitudes) == panel.Indicadores.Solicitudes &&
                panel.Distribucion.Sum(g => g.Peso) == panel.Indicadores.PesoVigente,
                "Cada nivel suma una sola vez cada solicitud y su peso.");
        Comprobar(azua.Distribucion.Single().Id == "m-0204" && municipio.Distribucion.Count == 2 &&
            distrito is { CantidadElegible: 11, PesoElegible: 110, Jornadas.Programadas: 1, Jornadas.SolicitudesAsignadas: 1 } &&
            distrito.Indicadores is { Solicitudes: 12, PesoVigente: 120, RegistrosResiduos: 2, UnidadesEquipos: 5 } &&
            distrito.Alertas.Single().Disponibilidad == jornada.Zonas.Single(g => g.MunicipioId == "m-0204") &&
            EstadisticasAmbientalesService.LeerPanel(c, LagunasEspaillat).Jornadas.Canceladas == 1 &&
            historicas.Distribucion.Single().Id is null && vacio.SinSolicitudes && vacio.Alertas.Count == 0 &&
            distritoNacional.Distribucion.Single().Id == "m-0101",
            "El distrito filtra las cifras, cuenta jornadas una vez y conserva la alerta del municipio completo.");
    }

    private static void Medir(SQLiteConnection c)
    {
        for (int i = 28; i <= 5_000; i++)
        {
            Insertar(c, i, i % 2 + 1, 10, i % 3 == 0 ? "m-0901" : "m-0204",
                i % 3 == 0 ? "dm-090105" : "dm-020402");
            c.Insert(new ResiduoElectronico { SolicitudId = i, Categoria = i % 2 == 0 ? "Monitor" : "Computadora",
                Descripcion = "Equipo ficticio", Cantidad = i % 4 + 1, PesoEstimado = 10 });
        }

        var argumentos = new List<object>();
        string filtro = LagunasAzua.Condicion("s", argumentos);
        void Plan(string titulo, string sql, object[] valores)
        {
            Console.WriteLine(titulo);
            foreach (var paso in c.Query<PasoPlan>($"EXPLAIN QUERY PLAN {sql}", valores))
                Console.WriteLine(paso.Detail);
        }
        Plan("Plan de conteo nacional filtrado", $"SELECT count(*) FROM Solicitudes s WHERE {filtro}", argumentos.ToArray());
        Plan("Plan de página del ciudadano", $"""
            SELECT s.Id FROM Solicitudes s WHERE s.UsuarioId = ? AND {filtro}
            ORDER BY s.FechaRegistro DESC, s.Id DESC LIMIT 20 OFFSET 20
            """, [1, .. argumentos]);
        Plan("Plan de categorías filtradas", $"""
            SELECT r.Categoria, count(*) FROM Solicitudes s JOIN Residuos r ON r.SolicitudId = s.Id
            WHERE {filtro} GROUP BY r.Categoria
            """, argumentos.ToArray());
        Medicion("Página administrativa con búsqueda y filtro", () => SolicitudService.LeerPaginaGestion(c, 2, "águila", FiltroGestion.Disponibles, LagunasAzua));
        Medicion("Página ciudadana", () => SolicitudService.LeerPaginaCiudadana(c, 1, 2, "", LagunasAzua));
        Medicion("Estadística global", () => EstadisticasAmbientalesService.LeerPanel(c, default));
        Medicion("Estadística de distrito", () => EstadisticasAmbientalesService.LeerPanel(c, LagunasAzua));
        var candidatas = c.Query<SolicitudRecoleccion>("""
            SELECT Id, Latitud, Longitud FROM Solicitudes
            WHERE MunicipioTerritorialId = 'm-0204' AND Latitud IS NOT NULL ORDER BY Id LIMIT 1000
            """);
        foreach (int n in new[] { 10, 50, 100, 500, 1_000 })
        {
            var seleccion = candidatas.Take(n).ToArray();
            Medicion($"Dispersión de {n} candidatas", () => PlanificadorRutas.DispersionMaximaKm(seleccion));
        }
    }

    private static void Medicion<T>(string nombre, Func<T> calcular)
    {
        _ = calcular();
        var duraciones = new double[7];
        for (int i = 0; i < duraciones.Length; i++)
        {
            long inicio = Stopwatch.GetTimestamp();
            _ = calcular();
            duraciones[i] = Stopwatch.GetElapsedTime(inicio).TotalMilliseconds;
        }
        Array.Sort(duraciones);
        Console.WriteLine($"{nombre} en 5.000 solicitudes: mediana {duraciones[3]:0.###} ms, máximo {duraciones[^1]:0.###} ms.");
    }

    private sealed class PasoPlan
    {
        public string Detail { get; set; } = "";
    }

    private static void Comprobar(bool condicion, string mensaje)
    {
        if (!condicion)
            throw new InvalidOperationException(mensaje);
    }
}
