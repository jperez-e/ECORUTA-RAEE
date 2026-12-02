using System.Globalization;
using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;
using ECORUTA_RAEE.ViewModels;
using SQLite;

internal static class PruebasPersistenciaTerritorial
{
    internal static async Task EjecutarAsync()
    {
        await VerificarMigracionAsync();
        await VerificarServiciosAsync();
    }

    internal static async Task ElegirTerritorioAsync(SolicitudFormViewModel formulario,
        string municipio, string sector, string? distrito = null)
    {
        var catalogo = await ServicioTerritorial.Instancia.CargarAsync();
        var division = catalogo.ObtenerPorId(municipio)!;
        formulario.Territorio.Cargar(catalogo, null);
        formulario.Territorio.ElegirProvincia(catalogo.ObtenerPorId(division.PadreId));
        formulario.Territorio.ElegirMunicipio(division);
        formulario.Territorio.ElegirDistrito(catalogo.ObtenerPorId(distrito));
        formulario.Territorio.EscribirSector(sector);
    }

    internal static async Task InsertarHistoricaAsync(SolicitudRecoleccion solicitud)
    {
        var db = await EcoRutaDatabase.Instance.GetConnectionAsync();
        await db.RunInTransactionAsync(c =>
        {
            c.Execute("UPDATE SecuenciaCodigoSolicitud SET UltimoNumero = UltimoNumero + 1");
            long numero = c.ExecuteScalar<long>("SELECT UltimoNumero FROM SecuenciaCodigoSolicitud");
            solicitud.CodigoSolicitud = "SOL-" + numero.ToString("D4", CultureInfo.InvariantCulture);
            c.Insert(solicitud);
        });
    }

    internal static void QuitarEsquemaTerritorio(SQLiteConnection db)
    {
        PruebasJornadasTerritoriales.RestaurarEsquemaV7(db);
        db.Execute("DROP TRIGGER ProtegerTerritorioSolicitudAsignada");
        db.Execute("DROP TRIGGER ImpedirTerritorioEnJornadaHistorica");
        db.Execute("ALTER TABLE Solicitudes DROP COLUMN SectorLocalidad");
        db.Execute("ALTER TABLE Solicitudes DROP COLUMN DistritoMunicipalId");
        db.Execute("ALTER TABLE Solicitudes DROP COLUMN MunicipioTerritorialId");
    }

    internal static async Task VerificarMigracionAsync()
    {
        string ruta = Path.Combine(Microsoft.Maui.Storage.FileSystem.AppDataDirectory, $"v6-poblada-{Guid.NewGuid():N}.db3");
        var inicial = await new EcoRutaDatabase(ruta).GetConnectionAsync();
        await inicial.CloseAsync();
        using (var v6 = new SQLiteConnection(ruta))
        {
            v6.Execute("PRAGMA foreign_keys=ON");
            v6.RunInTransaction(() =>
            {
                QuitarEsquemaTerritorio(v6);
                v6.Execute("PRAGMA user_version=6");
                v6.Execute("""
                    INSERT INTO Usuarios VALUES
                    (3,'Cuenta de prueba','migracion@example.invalid',NULL,zeroblob(32),zeroblob(16),600000,1,'Ciudadano',1,1)
                    """);
                v6.Execute("INSERT INTO Sesiones VALUES (randomblob(32),3,100,NULL)");
                v6.Execute("""
                    INSERT INTO Solicitudes (Id,CodigoSolicitud,FechaRegistro,Zona,DireccionReferencia,Latitud,Longitud,Estado,
                        PesoTotalEstimado,SectorOtraZona,NombreContacto,TelefonoContacto,UsuarioId)
                    VALUES (7,'SOL-0010',1,'Herrera','Referencia de fixture',18.5,-70,'Pendiente',20,NULL,'Contacto de prueba',NULL,3),
                           (8,'SOL-0011',1,'Otra zona','Segunda referencia',NULL,NULL,'Pendiente',0,'Comunidad histórica',NULL,NULL,NULL)
                    """);
                v6.Execute("INSERT INTO Residuos VALUES (4,7,'Monitor','Fixture',2,20)");
                v6.Execute("INSERT INTO Jornadas VALUES (5,'Herrera',1,2,'Programada',1,'huella-fixture')");
                v6.Execute("INSERT INTO JornadaSolicitudes VALUES (5,7,1,1,0)");
                v6.Execute("UPDATE SecuenciaCodigoSolicitud SET UltimoNumero=41");
                v6.Execute("UPDATE ConfiguracionJornadas SET Cantidad=4");
                // Fuerza un fallo en el segundo ALTER, después de que el primero haya sido ejecutado.
                v6.Execute("ALTER TABLE Solicitudes ADD COLUMN DistritoMunicipalId TEXT");
            });
        }

        var baseMigrada = new EcoRutaDatabase(ruta);
        await RechazarAsync<SQLiteException>(async () => { await baseMigrada.GetConnectionAsync(); });
        using (var interrumpida = new SQLiteConnection(ruta))
        {
            Verificar(interrumpida.ExecuteScalar<int>("PRAGMA user_version") == 6 &&
                interrumpida.GetTableInfo("Solicitudes").All(c => c.Name != "MunicipioTerritorialId") &&
                interrumpida.ExecuteScalar<int>("SELECT COUNT(*) FROM JornadaSolicitudes") == 1,
                "El fallo debe revertir el primer ALTER y conservar la versión y las asociaciones.");
            interrumpida.Execute("ALTER TABLE Solicitudes DROP COLUMN DistritoMunicipalId");
        }

        var migrada = await baseMigrada.GetConnectionAsync();
        Verificar(await migrada.ExecuteScalarAsync<int>("PRAGMA user_version") == 10 &&
            await migrada.ExecuteScalarAsync<string>("PRAGMA integrity_check") == "ok" &&
            await migrada.ExecuteScalarAsync<int>("SELECT count(*) FROM pragma_foreign_key_check") == 0 &&
            await migrada.ExecuteScalarAsync<int>("PRAGMA foreign_keys") == 1 &&
            await migrada.ExecuteScalarAsync<long>("SELECT UltimoNumero FROM SecuenciaCodigoSolicitud") == 41 &&
            await migrada.ExecuteScalarAsync<int>("SELECT Cantidad FROM ConfiguracionJornadas") == 4 &&
            await migrada.FindAsync<Usuario>(3) is { Correo: "migracion@example.invalid" } &&
            await migrada.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Sesiones WHERE UsuarioId=3") == 1 &&
            await migrada.FindAsync<SolicitudRecoleccion>(7) is
                { CodigoSolicitud: "SOL-0010", UsuarioId: 3, Zona: "Herrera", TerritorioConfirmado: false,
                    NombreContacto: "Contacto de prueba", Latitud: 18.5, Longitud: -70, PesoTotalEstimado: 20 } &&
            await migrada.FindAsync<SolicitudRecoleccion>(8) is { SectorOtraZona: "Comunidad histórica", TerritorioConfirmado: false } &&
            await migrada.FindAsync<ResiduoElectronico>(4) is { SolicitudId: 7, Cantidad: 2, PesoEstimado: 20 } &&
            await migrada.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Jornadas WHERE Id=5 AND Estado='Programada' AND MetodoRuta=1 AND HuellaRuta='huella-fixture'") == 1 &&
            await migrada.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM JornadaSolicitudes WHERE JornadaId=5 AND SolicitudId=7 AND Activa=1 AND OrdenRuta=1 AND DistanciaRutaKm=0") == 1,
            "La reapertura v10 debe conservar datos, relaciones, secuencia, umbrales y planificación.");
        await RechazarAsync<SQLiteException>(() => migrada.ExecuteAsync(
            "UPDATE Solicitudes SET CodigoSolicitud='sol-0010' WHERE Id=8"));
        await RechazarAsync<SQLiteException>(() => migrada.ExecuteAsync(
            "UPDATE Solicitudes SET MunicipioTerritorialId='m-3202' WHERE Id=7"));
        await migrada.CloseAsync();
        var reabierta = await new EcoRutaDatabase(ruta).GetConnectionAsync();
        Verificar(await reabierta.ExecuteScalarAsync<int>("PRAGMA user_version") == 10 &&
            await reabierta.FindAsync<SolicitudRecoleccion>(7) is { MunicipioTerritorialId: null }, "Reapertura idempotente.");
        await reabierta.ExecuteAsync("DELETE FROM Solicitudes WHERE Id=7");
        Verificar(await reabierta.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Residuos") == 0 &&
            await reabierta.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM JornadaSolicitudes") == 0 &&
            await reabierta.ExecuteScalarAsync<string>("SELECT Estado FROM Jornadas WHERE Id=5") == "Cancelada",
            "Las cascadas y la cancelación de una jornada vacía siguen funcionando en la copia de prueba.");
        await reabierta.CloseAsync();
        File.Delete(ruta);
    }

    private static async Task VerificarServiciosAsync()
    {
        const string gestion = "territorio-gestion@example.invalid", ciudadania = "territorio-ciudadania@example.invalid";
        string clave = Guid.NewGuid().ToString("N");
        var auth = Autenticacion.Instancia;
        var solicitudes = SolicitudService.Instancia;
        var jornadas = JornadaService.Instancia;
        await auth.AprovisionarAsync(new("Gestión de prueba", gestion, null), clave);
        await auth.RegistrarAsync(new("Ciudadanía de prueba", ciudadania, "809-555-0100"), clave);
        var (cuenta, _) = await auth.EntrarAsync(ciudadania, clave, false);
        var alta = new SolicitudRecoleccion { Zona = "Herrera", DireccionReferencia = "Referencia de prueba" };
        var equipo = new ResiduoElectronico { Categoria = "Monitor", Descripcion = "Equipo de prueba", Cantidad = 2, PesoEstimado = 51 };
        await RechazarAsync<TerritorioSolicitudInvalidoException>(() => solicitudes.GuardarSolicitudCompletaAsync(alta, [equipo], [], null));
        new DireccionTerritorial("m-3202", "dm-320603", "Sector de prueba").AplicarA(alta);
        await RechazarAsync<TerritorioSolicitudInvalidoException>(() => solicitudes.GuardarSolicitudCompletaAsync(alta, [equipo], [], null));
        new DireccionTerritorial("m-0101", null, "Sector de prueba").AplicarA(alta);
        var formulario = new SolicitudFormViewModel();
        await ElegirTerritorioAsync(formulario, "m-3206", "Conservar sector", "dm-320603");
        var catalogo = await ServicioTerritorial.Instancia.CargarAsync();
        formulario.Territorio.ElegirProvincia(catalogo.DistritoNacional);
        Verificar(formulario.Territorio is { OcultarMunicipio: true, Municipio.Id: "m-0101", Distrito: null, Sector: "Conservar sector" },
            "Cambiar provincia limpia los hijos, resuelve el Distrito Nacional y conserva el sector.");
        Verificar(await solicitudes.GuardarSolicitudCompletaAsync(alta, [equipo], [], null) &&
            alta is { UbicacionPendiente: true, Zona: "", CodigoSolicitud: "SOL-0001" } &&
            alta.UsuarioId == cuenta!.Id, "El alta nacional sin punto conserva la secuencia y tiene propietario.");
        Verificar(await solicitudes.ConfirmarUbicacionTerritorialAsync(alta, null, PuntoRecogida.Crear(18.5, -70)!),
            "El propietario puede completar un punto sin cambiar el territorio.");
        await auth.SalirAsync();
        await auth.RegistrarAsync(new("Otra cuenta de prueba", "territorio-otra@example.invalid", "829-555-0100"), clave);
        await auth.EntrarAsync("territorio-otra@example.invalid", clave, false);
        Verificar((await solicitudes.ObtenerPaginaCiudadanaAsync(1)).Total == 0 &&
            (await solicitudes.ObtenerVistaCiudadanaAsync(alta.Id)).Count == 0 &&
            !await solicitudes.ConfirmarUbicacionTerritorialAsync(alta, null, PuntoRecogida.Crear(18.4, -70)!),
            "Otra cuenta no puede leer ni modificar la solicitud.");
        await auth.SalirAsync();
        await auth.EntrarAsync(gestion, clave, false);
        var original = (await solicitudes.ObtenerPorIdAsync(alta.Id))!;
        new DireccionTerritorial("m-3202", null, "Herrera").AplicarA(original);
        Verificar(await solicitudes.ActualizarAsync(original) &&
            (await solicitudes.ObtenerPaginaGestionAsync(1, "Santo Domingo Oeste")).Registros.Single().Id == alta.Id &&
            (await jornadas.ObtenerVistaPreviaAsync("Herrera")).Solicitudes.Count == 0 &&
            await jornadas.CrearAsync("Herrera", DateTime.Today, [alta.Id]) is null,
            "La edición territorial funciona y la alta sigue fuera de la agrupación histórica.");
        var historica = new SolicitudRecoleccion { Zona = "Herrera", DireccionReferencia = "Referencia histórica",
            Latitud = 18.5, Longitud = -70, PesoTotalEstimado = 55 };
        await InsertarHistoricaAsync(historica);
        await auth.CrearRecolectorAsync(new("Campo territorial", "territorio-campo@example.invalid", null), clave);
        int responsable = (await auth.RecolectoresAsync()).Single().Id;
        var activa = await jornadas.CrearAsync("Herrera", DateTime.Today, [historica.Id], responsable);
        var direccion = new DireccionTerritorial("m-3202", null, "Herrera");
        Verificar(activa is not null &&
            !await solicitudes.ConfirmarUbicacionTerritorialAsync(historica, direccion, null),
            "La confirmación de territorio queda bloqueada mientras la jornada está activa.");
        Verificar(await jornadas.CancelarAsync(activa!.Id) &&
            await solicitudes.ConfirmarUbicacionTerritorialAsync(historica, direccion, null) &&
            await solicitudes.ObtenerPorIdAsync(historica.Id) is { Zona: "Herrera", SectorLocalidad: "Herrera", Latitud: 18.5 } &&
            (await jornadas.ObtenerVistaPreviaAsync("Herrera")).Solicitudes.Count == 0,
            "Tras cancelar se puede confirmar el territorio sin perder el punto ni la etiqueta histórica.");
        await auth.SalirAsync();
    }

    private static async Task RechazarAsync<T>(Func<Task> accion) where T : Exception
    {
        try { await accion(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Se esperaba un rechazo {typeof(T).Name}.");
    }

    private static void Verificar(bool condicion, string mensaje)
    {
        if (!condicion)
            throw new InvalidOperationException(mensaje);
    }
}
