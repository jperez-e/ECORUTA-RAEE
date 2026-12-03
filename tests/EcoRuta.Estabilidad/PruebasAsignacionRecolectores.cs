using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;
using ECORUTA_RAEE.ViewModels;
using SQLite;

internal static class PruebasAsignacionRecolectores
{
    internal static void RestaurarEsquemaV8(SQLiteConnection c)
    {
        PruebasEjecucionJornadas.RestaurarEsquemaV9(c);
        c.Execute("DROP TRIGGER IF EXISTS ProtegerCuentaRecolectorAsignado");
        c.Execute("DROP TRIGGER IF EXISTS ProtegerHistorialRecolectoresEdicion");
        c.Execute("DROP TRIGGER IF EXISTS ProtegerHistorialRecolectoresEliminacion");
        c.Execute("DROP TRIGGER IF EXISTS ValidarRecolectorJornada");
        c.Execute("DROP VIEW IF EXISTS RecolectorJornadaVigente");
        c.Execute("DROP TABLE IF EXISTS HistorialRecolectoresJornada");
        c.Execute("PRAGMA user_version = 8");
    }

    internal static async Task VerificarMigracionAsync()
    {
        string ruta = Path.Combine(Microsoft.Maui.Storage.FileSystem.AppDataDirectory, $"asignacion-{Guid.NewGuid():N}.db3");
        var nueva = await new EcoRutaDatabase(ruta).GetConnectionAsync();
        Verificar(await nueva.ExecuteScalarAsync<int>("PRAGMA user_version") == 11, "Una instalación nueva alcanza v11.");
        await nueva.CloseAsync();
        using (var v8 = new SQLiteConnection(ruta))
        {
            v8.RunInTransaction(() =>
            {
                RestaurarEsquemaV8(v8);
                v8.Execute("INSERT INTO Usuarios VALUES (1,'Prueba','v8@example.invalid',NULL,zeroblob(32),zeroblob(24),600000,1,'Ciudadano',1,1)");
                v8.Execute("INSERT INTO Sesiones VALUES (zeroblob(32),1,100,NULL)");
                v8.Execute("""
                    INSERT INTO Solicitudes (Id,CodigoSolicitud,FechaRegistro,Zona,DireccionReferencia,Latitud,Longitud,Estado,PesoTotalEstimado,UsuarioId)
                    VALUES(1,'SOL-0050',1,'Herrera','Prueba',18.5,-70,'Pendiente',56,1)
                    """);
                v8.Execute("INSERT INTO Residuos VALUES(1,1,'Monitor','Prueba',2,56)");
                v8.Execute("INSERT INTO Jornadas VALUES (1,'Herrera',1,2,'Programada',1,'huella-fixture',NULL),(2,'Herrera',1,2,'Cancelada',NULL,NULL,NULL)");
                v8.Execute("INSERT INTO JornadaSolicitudes VALUES (1,1,1,1,NULL)");
                v8.Execute("UPDATE SecuenciaCodigoSolicitud SET UltimoNumero=50");
                v8.Execute("UPDATE ConfiguracionJornadas SET Cantidad=4");
                v8.Execute("CREATE INDEX IX_HistorialRecolectores_Responsable ON Jornadas (Zona)");
            });
        }
        var database = new EcoRutaDatabase(ruta);
        await RechazarAsync<SQLiteException>(() => database.GetConnectionAsync());
        using (var fallida = new SQLiteConnection(ruta))
        {
            Verificar(fallida.ExecuteScalar<int>("PRAGMA user_version") == 8 &&
                fallida.ExecuteScalar<int>("SELECT COUNT(*) FROM sqlite_master WHERE name='HistorialRecolectoresJornada'") == 0,
                "El fallo de migración revierte la tabla nueva y conserva v8.");
            fallida.Execute("DROP INDEX IX_HistorialRecolectores_Responsable");
        }

        var db = await database.GetConnectionAsync();
        Verificar(await db.ExecuteScalarAsync<int>("PRAGMA user_version") == 11 &&
            await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM HistorialRecolectoresJornada") == 0 &&
            await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Jornadas WHERE Estado='Cancelada'") == 1 &&
            await db.ExecuteScalarAsync<string>("SELECT HuellaRuta FROM Jornadas WHERE Id=1") == "huella-fixture" &&
            await db.ExecuteScalarAsync<int>("SELECT OrdenRuta FROM JornadaSolicitudes WHERE Activa=1") == 1 &&
            await db.ExecuteScalarAsync<int>("SELECT UltimoNumero FROM SecuenciaCodigoSolicitud") == 50 &&
            await db.ExecuteScalarAsync<int>("SELECT Cantidad FROM ConfiguracionJornadas") == 4 &&
            await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM TerritoriosJornada") == 393 &&
            await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Usuarios JOIN Sesiones ON UsuarioId=Usuarios.Id") == 1 &&
            await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Solicitudes s JOIN Residuos r ON r.SolicitudId=s.Id WHERE s.UsuarioId=1") == 1 &&
            await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM pragma_foreign_key_check") == 0,
            "Migrar conserva el historial, los datos y las referencias, sin asignar un recolector automáticamente.");
        await db.CloseAsync();
        File.Delete(ruta);
    }

    internal static async Task VerificarServiciosAsync(string? correoGestor = null, string? claveGestor = null)
    {
        var auth = Autenticacion.Instancia;
        var servicio = JornadaService.Instancia;
        var solicitudes = SolicitudService.Instancia;
        string clave = Guid.NewGuid().ToString("N");
        const string correoA = "asignacion-a@example.invalid", correoB = "asignacion-b@example.invalid";
        const string correoCiudadano = "asignacion-ciudadano@example.invalid", correoOtro = "asignacion-otro@example.invalid";
        if (correoGestor is null)
        {
            correoGestor = "asignacion-gestor@example.invalid";
            claveGestor = clave;
            await auth.AprovisionarAsync(new("Gestión de asignaciones", correoGestor, null), clave);
        }
        await auth.RegistrarAsync(new("Propietario", correoCiudadano, "809-555-0100"), clave);
        await auth.RegistrarAsync(new("Otro ciudadano", correoOtro, "829-555-0100"), clave);
        var propietario = (await auth.EntrarAsync(correoCiudadano, clave, false)).Identidad!;
        var solicitud = new SolicitudRecoleccion { DireccionReferencia = "Prueba", Latitud = 18.5, Longitud = -70 };
        new DireccionTerritorial("m-0101", null, "Sector de prueba").AplicarA(solicitud);
        Verificar(await solicitudes.GuardarSolicitudCompletaAsync(solicitud,
            [new ResiduoElectronico { Categoria = "Monitor", Descripcion = "Equipo de prueba", Cantidad = 2, PesoEstimado = 1000 }], [], null),
            "El propietario registra la solicitud.");
        await auth.SalirAsync();
        var gestor = (await auth.EntrarAsync(correoGestor, claveGestor!, false)).Identidad!;
        await auth.CrearRecolectorAsync(new("Responsable A", correoA, null), clave);
        await auth.CrearRecolectorAsync(new("Responsable B", correoB, null), clave);
        var cuentas = await auth.RecolectoresAsync();
        int a = cuentas.Single(r => r.Correo == correoA).Id;
        int b = cuentas.Single(r => r.Correo == correoB).Id;
        await auth.EstadoRecolectorAsync(b, false);
        DateTime fecha = DateTime.Today.AddDays(15);
        var ids = new[] { solicitud.Id };
        Verificar(await servicio.CrearMunicipalAsync("m-0101", fecha, ids) is null &&
            await servicio.CrearMunicipalAsync("m-0101", fecha, ids, b) is null &&
            await servicio.CrearMunicipalAsync("m-0101", fecha, ids, gestor.Id) is null &&
            await servicio.CrearMunicipalAsync("m-0101", fecha, ids, propietario.Id) is null &&
            await servicio.CrearMunicipalAsync("m-0101", fecha, ids, a, jornadasConfirmadas: 1) is null,
            "Solo se programa con recolector activo, rol correcto y carga vigente.");
        var jornada = await servicio.CrearMunicipalAsync("m-0101", fecha, ids, a);
        Verificar(jornada is not null && await servicio.CrearMunicipalAsync("m-0101", fecha, ids, a, 1) is null,
            "La programación asigna un responsable y no duplica las paradas.");
        int id = jornada!.Id;
        var db = await EcoRutaDatabase.Instance.GetConnectionAsync();
        var rutaGenerada = await servicio.GenerarRutaAsync(id);
        var rutaReabierta = await servicio.ObtenerDetalleAsync(id);
        int ordenesActivas = await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM JornadaSolicitudes WHERE JornadaId=? AND Activa=1 AND OrdenRuta IS NOT NULL", id);
        Verificar(rutaGenerada?.Ruta is { Metodo: MetodoRuta.VecinoMasCercano, Paradas.Count: 1 } &&
            ordenesActivas == 1 && rutaReabierta?.Ruta is { Paradas.Count: 1 },
            "Una jornada programada con recolector y paradas reservadas genera, persiste y vuelve a cargar su orden.");
        var huella = await db.ExecuteScalarAsync<string>("SELECT HuellaRuta FROM Jornadas WHERE Id=?", id);
        int sinAsignar = await InsertarJornadaHistoricaAsync(db, fecha);
        await RechazarAsync<RecolectorConJornadasException>(() => auth.EstadoRecolectorAsync(a, false));
        await auth.EstadoRecolectorAsync(b, true);
        await auth.SalirAsync();
        await auth.EntrarAsync(correoA, clave, false);
        var detalle = new DetalleCampoViewModel(id, solicitud.Id);
        Verificar((await detalle.ActualizarAsync()).Datos is not null &&
            await servicio.ObtenerMapaCampoAsync(id, solicitud.Id) is not null &&
            await servicio.ObtenerConsultaCampoAsync(sinAsignar) is null &&
            await servicio.ObtenerResumenPortadaCampoAsync() is { Jornadas: 1, Paradas: 1, Unidades: 2, Peso: 1000 },
            "Portada, mapa, detalle e indicadores se limitan a las asignaciones propias.");
        await auth.SalirAsync();
        await auth.EntrarAsync(correoB, clave, false);
        Verificar((await servicio.ObtenerPortadaCampoAsync()).Count == 0 && await servicio.ObtenerConsultaCampoAsync(id, solicitud.Id) is null &&
            !await servicio.PuedeVerMapaCampoAsync(id, solicitud.Id), "Otro recolector no obtiene acceso por ID.");
        await auth.SalirAsync();
        await auth.EntrarAsync(correoGestor, claveGestor!, false);
        Verificar(!await servicio.AsignarRecolectorAsync(id, b, 1, 0, "") &&
            await servicio.AsignarRecolectorAsync(id, b, 1, 0, "Cambio de turno") &&
            !await servicio.AsignarRecolectorAsync(id, a, 1, 0, "Vista antigua"),
            "La reasignación requiere motivo y protege la revisión vigente.");
        var historial = await servicio.HistorialRecolectoresAsync(id);
        Verificar(historial.Count == 2 && historial[0] is { RecolectorId: var responsable, Anterior: "Responsable A", Motivo: "Cambio de turno" } &&
            responsable == b && await db.ExecuteScalarAsync<string>("SELECT HuellaRuta FROM Jornadas WHERE Id=?", id) == huella &&
            (await servicio.ObtenerDetalleAsync(id))?.Ruta is not null, "El historial y la huella sobreviven a la reasignación.");
        await db.CloseAsync();
        var otra = await new EcoRutaDatabase(Path.Combine(Microsoft.Maui.Storage.FileSystem.AppDataDirectory, "ecoruta-raee.db3")).GetConnectionAsync();
        Verificar(await otra.ExecuteScalarAsync<int>("SELECT RecolectorId FROM RecolectorJornadaVigente WHERE JornadaId=?", id) == b,
            "El nuevo responsable se conserva al reabrir.");
        await auth.SalirAsync();
        await auth.EntrarAsync(correoA, clave, false);
        Verificar((await detalle.ActualizarAsync()).Datos is null && detalle.Vista is null &&
            !await servicio.PuedeVerMapaCampoAsync(id, solicitud.Id),
            "Una vista anterior pierde acceso al revalidar.");
        Verificar(await servicio.ObtenerResumenPortadaCampoAsync() is { Jornadas: 0, Paradas: 0, Proxima: null },
            "La portada del responsable anterior deja de contar la jornada.");
        await auth.SalirAsync();
        await auth.EntrarAsync(correoB, clave, false);
        Verificar(await servicio.ObtenerResumenPortadaCampoAsync() is { Jornadas: 1, Paradas: 1, Proxima: { Id: var idProxima } } &&
            idProxima == id, "La portada del nuevo responsable incorpora la jornada reasignada.");
        await auth.SalirAsync();
        await auth.EntrarAsync(correoCiudadano, clave, false);
        Verificar((await solicitudes.ObtenerVistaCiudadanaAsync(solicitud.Id)).Single().RecolectorResponsable == "Responsable B",
            "El propietario consulta al nuevo responsable.");
        await auth.SalirAsync();
        await auth.EntrarAsync(correoOtro, clave, false);
        Verificar((await solicitudes.ObtenerVistaCiudadanaAsync(solicitud.Id)).Count == 0, "Otro ciudadano no ve la solicitud ni al responsable.");
        await auth.SalirAsync();
        await auth.EntrarAsync(correoGestor, claveGestor!, false);
        Verificar(await servicio.CancelarAsync(id) && !await servicio.AsignarRecolectorAsync(id, a, 2, 0, "Cancelada") &&
            (await servicio.HistorialRecolectoresAsync(id)).Count == 2, "Cancelar conserva el historial y bloquea nuevas asignaciones.");
        await auth.EstadoRecolectorAsync(b, false);
        await auth.SalirAsync();
        Console.WriteLine("APROBADO: asignación, reasignación, historial, aislamiento y conservación del recorrido.");
    }

    private static async Task<int> InsertarJornadaHistoricaAsync(SQLiteAsyncConnection db, DateTime fecha)
    {
        int id = 0;
        await db.RunInTransactionAsync(c =>
        {
            c.Execute("INSERT INTO Jornadas(Zona,FechaCreacion,FechaProgramada,Estado) VALUES ('Herrera',1,?,'Programada')", fecha);
            id = c.ExecuteScalar<int>("SELECT last_insert_rowid()");
        });
        return id;
    }

    private static async Task RechazarAsync<T>(Func<Task> accion) where T : Exception
    {
        try { await accion(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Se esperaba {typeof(T).Name}.");
    }

    private static void Verificar(bool condicion, string mensaje)
    {
        if (!condicion)
            throw new InvalidOperationException(mensaje);
    }
}
