using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;
using SQLite;

internal static class PruebasJornadasTerritoriales
{
    internal static void RestaurarEsquemaV7(SQLiteConnection c)
    {
        PruebasAsignacionRecolectores.RestaurarEsquemaV8(c);
        c.Execute("DROP TRIGGER ValidarAsignacionJornada");
        c.Execute("DROP TRIGGER ValidarMunicipioJornada");
        c.Execute("DROP TRIGGER ProtegerMunicipioJornada");
        c.Execute("DROP INDEX IX_Solicitudes_MunicipioTerritorialId");
        c.Execute("ALTER TABLE Jornadas DROP COLUMN MunicipioTerritorialId");
        c.Execute("DROP TABLE TerritoriosJornada");
        c.Execute("""
            CREATE TRIGGER ValidarAsignacionJornada BEFORE INSERT ON JornadaSolicitudes
            WHEN NEW.Activa <> 1 OR NOT EXISTS (
                SELECT 1 FROM Jornadas j JOIN Solicitudes s ON s.Id = NEW.SolicitudId
                WHERE j.Id = NEW.JornadaId AND j.Estado = 'Programada' AND s.Estado = 'Pendiente'
                AND trim(s.Zona) = j.Zona COLLATE NOCASE)
            BEGIN SELECT RAISE(ABORT, 'Asignación histórica inválida.'); END
            """);
        c.Execute("""
            CREATE TRIGGER ImpedirTerritorioEnJornadaHistorica BEFORE INSERT ON JornadaSolicitudes
            WHEN EXISTS (SELECT 1 FROM Solicitudes WHERE Id = NEW.SolicitudId AND MunicipioTerritorialId IS NOT NULL)
            BEGIN SELECT RAISE(ABORT, 'Programación territorial no habilitada.'); END
            """);
        c.Execute("PRAGMA user_version = 7");
    }

    internal static async Task VerificarMigracionAsync()
    {
        string ruta = Path.Combine(Microsoft.Maui.Storage.FileSystem.AppDataDirectory, $"jornadas-v7-{Guid.NewGuid():N}.db3");
        var inicial = await new EcoRutaDatabase(ruta).GetConnectionAsync();
        await inicial.CloseAsync();
        var historica = new SolicitudRecoleccion
        {
            Id = 7, CodigoSolicitud = "SOL-0007", FechaRegistro = new DateTime(1),
            Zona = "Herrera", DireccionReferencia = "Lugar de prueba",
            Latitud = 18.5, Longitud = -70, PesoTotalEstimado = 55
        };
        string huella = PlanificadorRutas.CalcularHuella([historica]);
        using (var v7 = new SQLiteConnection(ruta))
        {
            v7.Execute("PRAGMA foreign_keys = ON");
            v7.RunInTransaction(() =>
            {
                RestaurarEsquemaV7(v7);
                // Escribir solo los campos que pertenecían al registro histórico v7;
                // no depender del mapeo actual del modelo sobre una base degradada.
                v7.Execute("""
                    INSERT INTO Solicitudes
                        (Id, CodigoSolicitud, FechaRegistro, Zona, DireccionReferencia, Latitud, Longitud, Estado, PesoTotalEstimado)
                    VALUES (7, 'SOL-0007', 1, 'Herrera', 'Lugar de prueba', 18.5, -70, 'Pendiente', 55)
                    """);
                // El fixture se construye desde una base v11 degradada a v7. Nombrar
                // columnas evita que el orden físico de ALTER/DROP COLUMN cambie
                // el estado o la zona que valida el trigger histórico v7.
                v7.Execute("""
                    INSERT INTO Jornadas
                        (Id, Zona, FechaCreacion, FechaProgramada, Estado, MetodoRuta, HuellaRuta)
                    VALUES (3, 'Herrera', 1, 2, 'Programada', 1, ?)
                    """, huella);
                Verificar(v7.ExecuteScalar<int>("""
                    SELECT COUNT(*) FROM Jornadas j JOIN Solicitudes s ON s.Id = 7
                    WHERE j.Id = 3 AND j.Estado = 'Programada' AND s.Estado = 'Pendiente'
                      AND trim(s.Zona) = j.Zona COLLATE NOCASE
                    """) == 1, "El fixture v7 debe representar una asignación histórica válida antes de insertarla.");
                v7.Execute("""
                    INSERT INTO JornadaSolicitudes
                        (JornadaId, SolicitudId, Activa, OrdenRuta, DistanciaRutaKm)
                    VALUES (3, 7, 1, 1, NULL)
                    """);
                v7.Execute("UPDATE ConfiguracionJornadas SET Cantidad=4, Peso=63");
                v7.Execute("UPDATE SecuenciaCodigoSolicitud SET UltimoNumero=90");
                // Falla tras crear y poblar la tabla de referencia.
                v7.Execute("ALTER TABLE Jornadas ADD COLUMN MunicipioTerritorialId TEXT");
            });
        }
        var database = new EcoRutaDatabase(ruta);
        await RechazarAsync<SQLiteException>(async () => { await database.GetConnectionAsync(); });
        using (var interrumpida = new SQLiteConnection(ruta))
        {
            Verificar(interrumpida.ExecuteScalar<int>("PRAGMA user_version") == 7 &&
                interrumpida.ExecuteScalar<int>("SELECT COUNT(*) FROM sqlite_master WHERE name='TerritoriosJornada'") == 0 &&
                interrumpida.ExecuteScalar<string>("SELECT HuellaRuta FROM Jornadas WHERE Id=3") == huella &&
                interrumpida.ExecuteScalar<int>("SELECT Activa FROM JornadaSolicitudes WHERE JornadaId=3") == 1,
                "La reversión conserva el esquema v7 y la jornada histórica.");
            interrumpida.Execute("ALTER TABLE Jornadas DROP COLUMN MunicipioTerritorialId");
        }
        var v8 = await database.GetConnectionAsync();
        Verificar(await v8.ExecuteScalarAsync<int>("PRAGMA user_version") == 11 &&
            await v8.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM TerritoriosJornada WHERE MunicipioPadreId IS NULL") == 158 &&
            await v8.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM TerritoriosJornada WHERE MunicipioPadreId IS NOT NULL") == 235 &&
            await v8.FindAsync<JornadaRecoleccion>(3) is { MunicipioTerritorialId: null, Zona: "Herrera" } &&
            await v8.ExecuteScalarAsync<string>("SELECT HuellaRuta FROM Jornadas WHERE Id=3") == huella &&
            await v8.ExecuteScalarAsync<int>("SELECT OrdenRuta FROM JornadaSolicitudes WHERE JornadaId=3") == 1 &&
            await v8.ExecuteScalarAsync<int>("SELECT Cantidad FROM ConfiguracionJornadas") == 4 &&
            await v8.ExecuteScalarAsync<int>("SELECT UltimoNumero FROM SecuenciaCodigoSolicitud") == 90 &&
            await v8.ExecuteScalarAsync<int>("SELECT count(*) FROM pragma_foreign_key_check") == 0 &&
            await v8.ExecuteScalarAsync<string>("PRAGMA integrity_check") == "ok",
            "La migración conserva identidad, orden, huella, configuración, secuencia y claves.");
        await v8.RunInTransactionAsync(c => Verificar(JornadaService.LeerPortadaCampo(c).Single().Orden == EstadoOrdenCampo.Vigente,
            "La ruta histórica debe seguir vigente después de migrar, sin regenerarla."));
        await v8.CloseAsync();
        File.Delete(ruta);
    }

    internal static async Task VerificarServiciosAsync()
    {
        const string gestor = "municipios-gestion@example.invalid";
        const string ciudadano = "municipios-ciudadania@example.invalid";
        const string recolector = "municipios-campo@example.invalid";
        string clave = Guid.NewGuid().ToString("N");
        var auth = Autenticacion.Instancia;
        await auth.AprovisionarAsync(new("Gestión de prueba", gestor, null), clave);
        await auth.RegistrarAsync(new("Ciudadanía de prueba", ciudadano, "809-555-0100"), clave);
        await auth.EntrarAsync(gestor, clave, false);
        await auth.CrearRecolectorAsync(new("Campo de prueba", recolector, null), clave);

        int responsable = (await auth.RecolectoresAsync()).Single().Id;
        var servicio = JornadaService.Instancia;
        var solicitudes = SolicitudService.Instancia;
        var db = await EcoRutaDatabase.Instance.GetConnectionAsync();

        async Task<SolicitudRecoleccion> Solicitud(string municipio, double peso,
            string? distrito = null, double? latitud = 18.7)
        {
            var nueva = new SolicitudRecoleccion { DireccionReferencia = "Punto de prueba",
                Latitud = latitud, Longitud = latitud.HasValue ? -70.4 : null, PesoTotalEstimado = peso };
            new DireccionTerritorial(municipio, distrito, "Sector de prueba").AplicarA(nueva);
            await solicitudes.CrearAsync(nueva);
            return nueva;
        }

        var a = await Solicitud("m-0204", 10, "dm-020402");
        var b = await Solicitud("m-0204", 10, latitud: 18.8);
        var c = await Solicitud("m-0204", 10, latitud: 18.71);
        var sobrante = await Solicitud("m-0204", 5, latitud: 18.69);
        var homonimo = await Solicitud("m-0901", 50, "dm-090105");
        var dn = await Solicitud("m-0101", 50);
        await Solicitud("m-0101", 90, latitud: null);
        var malDistrito = await Solicitud("m-0204", 70);
        await db.ExecuteAsync("UPDATE Solicitudes SET DistritoMunicipalId='dm-090105' WHERE Id=?", malDistrito.Id);
        var historica = new SolicitudRecoleccion { Zona = "Herrera", DireccionReferencia = "Referencia anterior",
            Latitud = 18.6, Longitud = -70, PesoTotalEstimado = 60 };
        await PruebasPersistenciaTerritorial.InsertarHistoricaAsync(historica);

        var panel = await servicio.ObtenerPanelAsync();
        var grupos = panel.Zonas.Where(z => z.MunicipioId is not null).ToDictionary(z => z.MunicipioId!);
        Verificar(grupos.Count == 3 && grupos["m-0204"] is { Cantidad: 4, Peso: 35, AlcanzaUmbral: true } &&
            grupos["m-0901"] is { Cantidad: 1, Peso: 50, AlcanzaUmbral: true } &&
            grupos["m-0101"] is { ProvinciaId: "dn-01", Cantidad: 1, Peso: 50, AlcanzaUmbral: true } &&
            panel.Zonas.Single(z => z.MunicipioId is null).Zona == "Herrera",
            "Distrito Nacional, homónimos, territorios y zonas históricas forman grupos separados.");
        var indicadores = await EstadisticasAmbientalesService.Instancia.ObtenerGestionAsync();
        Verificar(indicadores.Panel.CantidadElegible == panel.Zonas.Sum(z => z.Cantidad) &&
            indicadores.Alertas.Any(ap => ap.Clave == "MunicipioId" && Equals(ap.Valor, "m-0204")),
            "La disponibilidad y las alertas comparten la agrupación.");

        var previa = await servicio.ObtenerVistaMunicipalAsync("m-0204") ?? throw new InvalidOperationException();
        Verificar(previa.Solicitudes.Select(s => s.Id).ToHashSet().SetEquals([a.Id, b.Id, c.Id, sobrante.Id]) &&
            PlanificadorRutas.DispersionMaximaKm([a, b, c]) > 10 &&
            await servicio.CrearMunicipalAsync("m-0204", DateTime.Today, [a.Id, b.Id], responsable) is null &&
            await servicio.CrearMunicipalAsync("m-0204", DateTime.Today, [a.Id, b.Id, homonimo.Id], responsable) is null &&
            await servicio.CrearMunicipalAsync("m-0204", DateTime.Today, [a.Id, a.Id, c.Id], responsable) is null &&
            await servicio.CrearMunicipalAsync("dm-020402", DateTime.Today, [a.Id], responsable) is null,
            "Solo se acepta un subconjunto distinto, del mismo municipio y que alcance un umbral.");
        await servicio.GuardarUmbralesAsync(new(4, 60));
        Verificar(await servicio.CrearMunicipalAsync("m-0204", DateTime.Today, [a.Id, b.Id, c.Id], responsable) is null &&
            await servicio.CrearMunicipalAsync("m-0901", DateTime.Today, [homonimo.Id], responsable) is null,
            "Se revalidan los umbrales vigentes y los dos modos de alcanzarlos.");
        await servicio.GuardarUmbralesAsync(new(3, 50));

        var simultaneas = await Task.WhenAll(
            servicio.CrearMunicipalAsync("m-0204", DateTime.Today, [a.Id, b.Id, c.Id], responsable),
            servicio.CrearMunicipalAsync("m-0204", DateTime.Today.AddDays(1), [a.Id, c.Id, sobrante.Id], responsable));
        var activa = simultaneas.OfType<JornadaRecoleccion>().Single();
        var enRuta = activa.Solicitudes.Select(s => s.Id).ToHashSet();
        Verificar(enRuta.Count == 3 && activa.MunicipioTerritorialId == "m-0204" &&
            (await servicio.ObtenerVistaMunicipalAsync("m-0204"))!.Solicitudes.Count == 1,
            "Dos programaciones solapadas solo pueden asignar las solicitudes una vez.");
        int cargaHoy = (await servicio.RecolectoresDisponiblesAsync(DateTime.Today)).Single(r => r.Id == responsable).Jornadas;
        var porPeso = await servicio.CrearMunicipalAsync("m-0101", DateTime.Today, [dn.Id], responsable, cargaHoy);
        Verificar(porPeso is not null, "Distrito Nacional puede programarse solo por peso.");
        await RechazarAsync<SQLiteException>(() => db.ExecuteAsync(
            "INSERT INTO JornadaSolicitudes VALUES (?,?,1,NULL,NULL)", activa.Id, homonimo.Id));
        await RechazarAsync<SQLiteException>(() => db.ExecuteAsync(
            "INSERT INTO JornadaSolicitudes VALUES (?,?,1,NULL,NULL)", activa.Id, malDistrito.Id));
        await RechazarAsync<SQLiteException>(() => db.ExecuteAsync(
            "UPDATE Solicitudes SET SectorLocalidad='Cambio no autorizado' WHERE Id=?", a.Id));
        await RechazarAsync<SQLiteException>(() => db.ExecuteAsync(
            "UPDATE Jornadas SET MunicipioTerritorialId='m-0901' WHERE Id=?", activa.Id));

        var generada = await servicio.GenerarRutaAsync(activa.Id);
        Verificar(generada?.Ruta is { Metodo: MetodoRuta.VecinoMasCercano } ruta &&
            ruta.Paradas.Select(p => p.Solicitud.Id).ToHashSet().SetEquals(enRuta) &&
            (await servicio.ObtenerConsultaCampoAsync(activa.Id)) is { OrdenVigente: true } campo &&
            PlanificadorRutas.CalcularHuella(generada.Solicitudes, "m-0204") !=
                PlanificadorRutas.CalcularHuella(generada.Solicitudes) &&
            campo.Resumen.MunicipioId == "m-0204",
            "La ruta y la consulta de campo conservan exactamente las paradas seleccionadas.");
        var resumenActivo = (await servicio.ObtenerPanelAsync()).Resumenes[activa.Id];
        Verificar(resumenActivo.Paradas == activa.Solicitudes.Count &&
            resumenActivo.Peso == activa.PesoTotal && resumenActivo.Orden == EstadoOrdenCampo.Vigente &&
            resumenActivo.Metodo == MetodoRuta.VecinoMasCercano,
            "El listado del gestor resume las asociaciones y usa el mismo criterio de vigencia que el detalle.");
        var editada = (await solicitudes.ObtenerPorIdAsync(a.Id))!;
        editada.Latitud = 18.75;
        Verificar(await solicitudes.ActualizarAsync(editada) &&
            (await servicio.ObtenerDetalleAsync(activa.Id)) is { RutaDesactualizada: true } &&
            (await servicio.ObtenerPanelAsync()).Resumenes[activa.Id].Orden == EstadoOrdenCampo.Desactualizado &&
            await servicio.GenerarRutaAsync(activa.Id) is { Ruta: not null },
            "El cambio autorizado de coordenadas invalida la huella y permite regenerarla.");
        await db.CloseAsync();
        var reabierta = await new EcoRutaDatabase(Path.Combine(Microsoft.Maui.Storage.FileSystem.AppDataDirectory, "ecoruta-raee.db3")).GetConnectionAsync();
        Verificar(await reabierta.FindAsync<JornadaRecoleccion>(activa.Id) is { MunicipioTerritorialId: "m-0204" },
            "Se conserva el identificador territorial después de reabrir.");

        await auth.SalirAsync();
        await auth.EntrarAsync(ciudadano, clave, false);
        await RechazarAsync<UnauthorizedAccessException>(() => servicio.ObtenerVistaMunicipalAsync("m-0204"));
        await RechazarAsync<UnauthorizedAccessException>(() => servicio.ObtenerConsultaCampoAsync(activa.Id));
        await auth.SalirAsync();
        await auth.EntrarAsync(recolector, clave, false);
        Verificar(await servicio.ObtenerConsultaCampoAsync(activa.Id, a.Id) is not null &&
            await servicio.ObtenerConsultaCampoAsync(activa.Id, homonimo.Id) is null,
            "Campo consulta sus paradas y el mapa mediante los permisos existentes.");
        await RechazarAsync<UnauthorizedAccessException>(() => servicio.CrearMunicipalAsync("m-0901", DateTime.Today, [homonimo.Id], responsable));
        await RechazarAsync<UnauthorizedAccessException>(() => servicio.GenerarRutaAsync(activa.Id));
        await auth.SalirAsync();
        await auth.EntrarAsync(gestor, clave, false);
        Verificar(await servicio.CancelarAsync(activa.Id) &&
            (await servicio.ObtenerVistaMunicipalAsync("m-0204"))!.Solicitudes.Count == 4 &&
            await servicio.ObtenerConsultaCampoAsync(activa.Id) is null,
            "Cancelar conserva el historial y libera las solicitudes del municipio.");
        var historial = await servicio.ObtenerPanelAsync();
        Verificar(historial.Jornadas.Single(j => j.Id == activa.Id).Estado == JornadaRecoleccion.Cancelada &&
            historial.Resumenes[activa.Id].Paradas == activa.Solicitudes.Count,
            "La ficha cancelada conserva las paradas históricas sin reactivarlas para el recolector.");
        await auth.SalirAsync();
    }

    private static async Task RechazarAsync<T>(Func<Task> operacion) where T : Exception
    {
        try { await operacion(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Se esperaba {typeof(T).Name}.");
    }

    private static void Verificar(bool condicion, string mensaje)
    {
        if (!condicion)
            throw new InvalidOperationException(mensaje);
    }
}
