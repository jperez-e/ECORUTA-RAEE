using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;
using SQLite;

internal static class PruebasEjecucionJornadas
{
    internal static void RestaurarEsquemaV9(SQLiteConnection c)
    {
        PruebasConfirmacionCiudadana.RestaurarEsquemaV10(c);
        var triggers = c.QueryScalars<string>("""
            SELECT name FROM sqlite_schema WHERE type='trigger' AND
                (name GLOB 'ProtegerEjecucion_*' OR name IN
                ('ValidarInicioJornada','ValidarFinJornada','ValidarResultadoParada','ProtegerCuentaRecolectorAsignado'))
            """);
        foreach (var trigger in triggers)
            c.Execute($"DROP TRIGGER \"{trigger}\"");
        c.Execute("DROP VIEW IF EXISTS EventosEjecucionJornada");
        c.Execute("DROP VIEW IF EXISTS JornadasOperativas");
        c.Execute("DROP TABLE IF EXISTS ResultadosParada");
        c.Execute("DROP TABLE IF EXISTS EjecucionJornadas");
        c.Execute("""
            CREATE TRIGGER ProtegerCuentaRecolectorAsignado BEFORE UPDATE OF Activo,Rol ON Usuarios
            WHEN (NEW.Activo<>1 OR NEW.Rol<>'Recolector') AND EXISTS (
              SELECT 1 FROM RecolectorJornadaVigente a JOIN Jornadas j ON j.Id=a.JornadaId
              WHERE a.RecolectorId=OLD.Id AND j.Estado='Programada')
            BEGIN SELECT RAISE(ABORT,'El recolector tiene jornadas programadas.'); END
            """);
        c.Execute("PRAGMA user_version=9");
    }

    internal static async Task VerificarMigracionAsync()
    {
        string ruta = Path.Combine(Microsoft.Maui.Storage.FileSystem.AppDataDirectory, $"ejecucion-{Guid.NewGuid():N}.db3");
        var inicial = await new EcoRutaDatabase(ruta).GetConnectionAsync();
        Verificar(await inicial.ExecuteScalarAsync<int>("PRAGMA user_version") == 11, "SQLite vacío debe alcanzar v11.");
        await inicial.CloseAsync();
        using (var v9 = new SQLiteConnection(ruta))
        {
            v9.RunInTransaction(() =>
            {
                RestaurarEsquemaV9(v9);
                v9.Execute("""
                    INSERT INTO Usuarios VALUES
                    (1,'Gestión','gestion-v9@example.invalid',NULL,zeroblob(32),zeroblob(24),600000,1,'Gestor',1,1),
                    (2,'Campo','campo-v9@example.invalid',NULL,zeroblob(32),zeroblob(24),600000,1,'Recolector',1,1)
                    """);
                v9.Execute("INSERT INTO Sesiones VALUES(zeroblob(32),1,100,NULL)");
                v9.Execute("""
                    INSERT INTO Solicitudes (Id,CodigoSolicitud,FechaRegistro,Zona,DireccionReferencia,Latitud,Longitud,Estado,PesoTotalEstimado)
                    VALUES (1,'SOL-0001',1,'Herrera','Prueba',18.5,-70,'Pendiente',55)
                    """);
                v9.Execute("INSERT INTO Jornadas VALUES (1,'Herrera',1,2,'Programada',1,'huella-v9',NULL),(2,'Herrera',1,2,'Cancelada',NULL,NULL,NULL)");
                v9.Execute("INSERT INTO JornadaSolicitudes VALUES(1,1,1,1,NULL)");
                v9.Execute("INSERT INTO Residuos VALUES(1,1,'Monitor','Prueba',1,55)");
                v9.Execute("INSERT INTO HistorialRecolectoresJornada VALUES(1,1,NULL,2,1,100,NULL)");
                v9.Execute("CREATE INDEX UX_Ejecucion_EnCurso ON Jornadas(Zona)");
            });
        }
        var baseMigrada = new EcoRutaDatabase(ruta);
        await RechazarSqlAsync(() => baseMigrada.GetConnectionAsync());
        using (var fallida = new SQLiteConnection(ruta))
        {
            Verificar(fallida.ExecuteScalar<int>("PRAGMA user_version") == 9 &&
                fallida.ExecuteScalar<int>("SELECT COUNT(*) FROM sqlite_master WHERE name='EjecucionJornadas'") == 0,
                "Un fallo debe revertir la tabla recién creada y conservar la versión.");
            fallida.Execute("DROP INDEX UX_Ejecucion_EnCurso");
        }
        var db = await baseMigrada.GetConnectionAsync();
        Verificar(await db.ExecuteScalarAsync<int>("PRAGMA user_version") == 11 &&
            await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM EventosEjecucionJornada") == 0 &&
            await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Sesiones") == 1 &&
            await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM JornadaSolicitudes p JOIN Residuos r ON r.SolicitudId=p.SolicitudId WHERE p.Activa=1 AND p.OrdenRuta=1") == 1 &&
            await db.ExecuteScalarAsync<int>("SELECT RecolectorId FROM RecolectorJornadaVigente WHERE JornadaId=1") == 2 &&
            await db.ExecuteScalarAsync<string>("SELECT HuellaRuta FROM JornadasOperativas WHERE Id=1") == "huella-v9" &&
            await db.ExecuteScalarAsync<string>("SELECT Estado FROM JornadasOperativas WHERE Id=1") == "Programada" &&
            await db.ExecuteScalarAsync<string>("SELECT Estado FROM JornadasOperativas WHERE Id=2") == "Cancelada" &&
            await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM pragma_foreign_key_check") == 0,
            "La migración preserva responsables, sesiones y jornadas sin inventar resultados.");
        await db.CloseAsync();
        File.Delete(ruta);
    }

    internal static async Task VerificarServiciosAsync(string? correoGestor = null, string? claveGestor = null)
    {
        var auth = Autenticacion.Instancia;
        var servicio = JornadaService.Instancia;
        var solicitudes = SolicitudService.Instancia;
        string clave = Guid.NewGuid().ToString("N");
        const string campoA = "operacion-a@example.invalid", campoB = "operacion-b@example.invalid";
        const string ciudadano = "operacion-ciudadano@example.invalid", otro = "operacion-ajeno@example.invalid";
        if (correoGestor is null)
        {
            correoGestor = "operacion-gestor@example.invalid";
            claveGestor = clave;
            await auth.AprovisionarAsync(new("Gestor de prueba", correoGestor, null), clave);
        }
        await auth.RegistrarAsync(new("Ciudadano de prueba", ciudadano, "8095550100"), clave);
        await auth.RegistrarAsync(new("Otro ciudadano", otro, "8295550100"), clave);
        await auth.EntrarAsync(ciudadano, clave, false);

        async Task<SolicitudRecoleccion> CrearSolicitudAsync()
        {
            var s = new SolicitudRecoleccion { DireccionReferencia = "Lugar de prueba", Latitud = 18.5, Longitud = -70 };
            new DireccionTerritorial("m-0101", null, "Sector de prueba").AplicarA(s);
            Verificar(await solicitudes.GuardarSolicitudCompletaAsync(s,
                [new ResiduoElectronico { Categoria = "Monitor", Descripcion = "Prueba", Cantidad = 1, PesoEstimado = 100 }], [], null),
                "Se crea una solicitud con propietario.");
            return s;
        }
        var primera = await CrearSolicitudAsync();
        var segunda = await CrearSolicitudAsync();
        var reserva = await CrearSolicitudAsync();
        await auth.SalirAsync();
        await auth.EntrarAsync(correoGestor, claveGestor!, false);
        var antes = (await EstadisticasAmbientalesService.Instancia.ObtenerGestionAsync()).Panel.Jornadas;
        await auth.CrearRecolectorAsync(new("Responsable operativo", campoA, null), clave);
        await auth.CrearRecolectorAsync(new("Campo ajeno", campoB, null), clave);
        var cuentas = await auth.RecolectoresAsync();
        int a = cuentas.Single(c => c.Correo == campoA).Id;
        int b = cuentas.Single(c => c.Correo == campoB).Id;
        var fecha = DateTime.Today.AddDays(25);
        var jornada = (await servicio.CrearMunicipalAsync("m-0101", fecha, [primera.Id, segunda.Id], a))!;
        var otra = (await servicio.CrearMunicipalAsync("m-0101", fecha, [reserva.Id], a, 1))!;
        await servicio.GenerarRutaAsync(jornada.Id);
        var db = await EcoRutaDatabase.Instance.GetConnectionAsync();
        var huella = await db.ExecuteScalarAsync<string>("SELECT HuellaRuta FROM Jornadas WHERE Id=?", jornada.Id);
        await auth.SalirAsync();
        await auth.EntrarAsync(campoB, clave, false);
        Verificar(await servicio.ObtenerResumenPortadaCampoAsync() is
            { Jornadas: 0, Paradas: 0, Unidades: 0, Peso: 0, Proxima: null, EnCurso: null },
            "La portada del recolector sin asignaciones excluye los datos de la otra cuenta.");
        Verificar(!await servicio.IniciarAsync(jornada.Id) && await servicio.ObtenerConsultaCampoAsync(jornada.Id) is null,
            "Un recolector ajeno no puede iniciar ni consultar por ID.");
        await auth.SalirAsync();
        await auth.EntrarAsync(campoA, clave, false);
        Verificar(await servicio.ObtenerResumenPortadaCampoAsync() is
            { Jornadas: 2, Paradas: 3, Unidades: 3, Peso: 300, Proxima: not null, EnCurso: null },
            "La portada suma los datos de las paradas programadas del responsable.");
        var inicios = await Task.WhenAll(servicio.IniciarAsync(jornada.Id), servicio.IniciarAsync(jornada.Id));
        Verificar(inicios.Count(x => x) == 1 && !await servicio.IniciarAsync(otra.Id) && !await servicio.FinalizarAsync(jornada.Id),
            "Se impiden el inicio duplicado, la segunda jornada en curso y el cierre prematuro.");
        Verificar(!await servicio.RegistrarResultadoAsync(jornada.Id, reserva.Id) &&
            !await servicio.RegistrarResultadoAsync(jornada.Id, segunda.Id, "Otro motivo"),
            "La pertenencia y la descripción obligatoria se validan antes de escribir.");
        var dobles = await Task.WhenAll(servicio.RegistrarResultadoAsync(jornada.Id, primera.Id),
            servicio.RegistrarResultadoAsync(jornada.Id, primera.Id));
        Verificar(await servicio.ObtenerResumenPortadaCampoAsync() is
            { Jornadas: 1, Paradas: 2, Unidades: 2, Peso: 200, EnCurso: { Id: var enCurso }, Proxima: { Id: var proxima } } &&
            enCurso == jornada.Id && proxima == otra.Id,
            "Con una jornada en curso y otra programada, los totales excluyen la parada atendida.");
        Verificar(dobles.Count(x => x) == 1 && await servicio.RegistrarResultadoAsync(jornada.Id, segunda.Id, "Ciudadano ausente", "Prueba."),
            "Cada parada registra exactamente un resultado.");
        Verificar(await servicio.ObtenerResumenPortadaCampoAsync() is
            { Jornadas: 1, Paradas: 1, Unidades: 1, Peso: 100, EnCurso: not null },
            "Una incidencia tampoco sigue contando como parada pendiente.");
        await auth.SalirAsync();
        await auth.EntrarAsync(correoGestor, claveGestor!, false);
        Verificar(!await servicio.CancelarAsync(jornada.Id) &&
            !await servicio.AsignarRecolectorAsync(jornada.Id, b, 1, 0, "Prueba") &&
            await servicio.GenerarRutaAsync(jornada.Id) is null, "El gestor no altera una jornada en curso.");
        await RechazarSqlAsync(() => solicitudes.EliminarAsync(primera.Id));
        await RechazarSqlAsync(() => db.ExecuteAsync("UPDATE Solicitudes SET Latitud=1 WHERE Id=?", segunda.Id));
        try
        {
            await auth.EstadoRecolectorAsync(a, false);
            throw new InvalidOperationException("Se desactivó un recolector con jornadas vigentes.");
        }
        catch (RecolectorConJornadasException ex)
        {
            Verificar(ex.Jornadas.Any(j => j.Id == jornada.Id), "La protección incluye jornadas en curso.");
        }
        await servicio.CancelarAsync(otra.Id);
        await auth.SalirAsync();
        await auth.EntrarAsync(campoA, clave, false);
        await db.CloseAsync();
        Verificar((await servicio.ObtenerConsultaCampoAsync(jornada.Id)) is { Recogidas: 1, Incidencias: 1, Pendientes: 0 } &&
            await servicio.FinalizarAsync(jornada.Id) && !await servicio.FinalizarAsync(jornada.Id) &&
            !await servicio.IniciarAsync(jornada.Id) && !await servicio.RegistrarResultadoAsync(jornada.Id, segunda.Id) &&
            (await servicio.ObtenerPortadaCampoAsync()).All(j => j.Id != jornada.Id) &&
            (await servicio.ObtenerPortadaCampoAsync(historial: true)).Any(j => j.Id == jornada.Id) &&
            !await servicio.PuedeVerMapaCampoAsync(jornada.Id, primera.Id) &&
            (await servicio.ObtenerConsultaCampoAsync(jornada.Id, primera.Id))?.Paradas[0].Solicitud.TelefonoContacto is null,
            "Reabrir conserva progreso; finalizar lleva al historial y revoca operaciones y contacto.");
        Verificar(await servicio.ObtenerResumenPortadaCampoAsync() is
            { Jornadas: 0, Paradas: 0, Unidades: 0, Peso: 0, Proxima: null, EnCurso: null },
            "Una jornada finalizada no vuelve a aparecer en los indicadores de Inicio.");
        await auth.SalirAsync();
        await auth.EntrarAsync(correoGestor, claveGestor!, false);
        Verificar((await servicio.ObtenerVistaMunicipalAsync("m-0101"))!.Solicitudes.All(s => s.Id != primera.Id && s.Id != segunda.Id) &&
            await db.ExecuteScalarAsync<string>("SELECT HuellaRuta FROM Jornadas WHERE Id=?", jornada.Id) == huella &&
            await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM EventosEjecucionJornada WHERE JornadaId=?", jornada.Id) == 4,
            "El cierre mantiene las reservas, la huella y el historial operativo.");
        var despues = (await EstadisticasAmbientalesService.Instancia.ObtenerGestionAsync()).Panel.Jornadas;
        Verificar(despues.Finalizadas == antes.Finalizadas + 1 && despues.Recogidas == antes.Recogidas + 1 &&
            despues.Incidencias == antes.Incidencias + 1, "Los resultados se cuentan por separado.");
        await auth.EstadoRecolectorAsync(a, false);
        await auth.SalirAsync();
        Verificar((await auth.EntrarAsync(campoA, clave, false)).Identidad is null, "La cuenta desactivada no obtiene sesión.");
        try
        {
            await servicio.IniciarAsync(jornada.Id);
            throw new InvalidOperationException("Se permitió invocar el inicio sin una cuenta activa.");
        }
        catch (UnauthorizedAccessException) { }
        await auth.EntrarAsync(otro, clave, false);
        Verificar((await solicitudes.ObtenerVistaCiudadanaAsync(primera.Id)).Count == 0, "Un ciudadano ajeno no ve resultados.");
        await auth.SalirAsync();
        await auth.EntrarAsync(ciudadano, clave, false);
        Verificar((await solicitudes.ObtenerVistaCiudadanaAsync(primera.Id)).Single().EstadoVisual == "Recogida pendiente de confirmación" &&
            (await solicitudes.ObtenerVistaCiudadanaAsync(segunda.Id)).Single().EstadoVisual == "Incidencia",
            "El propietario ve el estado operativo real.");
        await auth.SalirAsync();
        Console.WriteLine("APROBADO: ejecución, incidencia, cierre, reservas y aislamiento.");
    }

    private static async Task RechazarSqlAsync(Func<Task> operacion)
    {
        try { await operacion(); }
        catch (SQLiteException) { return; }
        throw new InvalidOperationException("Se esperaba un rechazo de SQLite.");
    }

    private static void Verificar(bool condicion, string mensaje)
    {
        if (!condicion)
            throw new InvalidOperationException(mensaje);
    }
}
