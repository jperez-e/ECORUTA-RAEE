using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;
using SQLite;

internal static class PruebasConfirmacionCiudadana
{
    internal static void RestaurarEsquemaV10(SQLiteConnection c)
    {
        foreach (var trigger in new[] { "ValidarRespuestaCiudadana", "ValidarResolucionParada", "LiberarReservaReprogramacion",
            "ValidarNuevoIntento", "ProtegerAsignacionJornada", "ProtegerEjecucion_JornadaSolicitudes_UPDATE",
            "ProtegerEjecucion_RespuestasCiudadanas_UPDATE", "ProtegerEjecucion_RespuestasCiudadanas_DELETE",
            "ProtegerEjecucion_ResolucionesParada_UPDATE", "ProtegerEjecucion_ResolucionesParada_DELETE" })
            c.Execute($"DROP TRIGGER {trigger}");
        c.Execute("DROP VIEW CasosRecogida");
        c.Execute("DROP VIEW SeguimientoIntentos");
        c.Execute("DROP TABLE RespuestasCiudadanas");
        c.Execute("DROP TABLE ResolucionesParada");
        c.Execute("DROP INDEX IX_ResultadosParada_Solicitud");
        EcoRutaDatabase.CrearProteccionAsignacion(c);
        EcoRutaDatabase.CrearProteccion(c, "JornadaSolicitudes", "UPDATE",
            "EXISTS (SELECT 1 FROM EjecucionJornadas WHERE JornadaId IN (OLD.JornadaId,NEW.JornadaId))");
        EcoRutaDatabase.ProtegerDatosSolicitudes(c, conservarHistoricos: false);
        c.Execute("PRAGMA user_version=10");
    }

    internal static async Task VerificarMigracionAsync()
    {
        string ruta = Path.Combine(Microsoft.Maui.Storage.FileSystem.AppDataDirectory, $"seguimiento-{Guid.NewGuid():N}.db3");
        var instancia = new EcoRutaDatabase(ruta);
        try
        {
            var vacia = await instancia.GetConnectionAsync();
            Verificar(await vacia.ExecuteScalarAsync<int>("PRAGMA user_version") == 11 &&
                await vacia.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM SeguimientoIntentos") == 0, "Una base nueva llega vacía a v11.");
            await vacia.CloseAsync();
            using (var antigua = new SQLiteConnection(ruta))
            {
                antigua.RunInTransaction(() =>
                {
                    RestaurarEsquemaV10(antigua);
                    antigua.Execute("""
                        INSERT INTO Usuarios VALUES
                        (1,'Gestión','g-v10@example.invalid',NULL,zeroblob(32),zeroblob(24),600000,1,'Gestor',1,1),
                        (2,'Campo','r-v10@example.invalid',NULL,zeroblob(32),zeroblob(24),600000,1,'Recolector',1,1),
                        (3,'Ciudadanía','c-v10@example.invalid',NULL,zeroblob(32),zeroblob(24),600000,1,'Ciudadano',1,1)
                        """);
                    antigua.Execute("INSERT INTO Sesiones VALUES(zeroblob(32),1,100,NULL)");
                    antigua.Execute("""
                        INSERT INTO Solicitudes (Id,CodigoSolicitud,UsuarioId,FechaRegistro,Zona,DireccionReferencia,Latitud,Longitud,Estado,PesoTotalEstimado)
                        VALUES (1,'SOL-0001',3,1,'Herrera','Lugar de prueba',18.5,-70,'Pendiente',55),
                               (2,'SOL-0002',NULL,1,'Herrera','Otro lugar de prueba',18.5,-70,'Pendiente',55)
                        """);
                    antigua.Execute("INSERT INTO Jornadas VALUES(1,'Herrera',1,2,'Programada',1,'huella-v10',NULL)");
                    antigua.Execute("INSERT INTO JornadaSolicitudes VALUES(1,1,1,1,NULL),(1,2,1,2,NULL)");
                    antigua.Execute("INSERT INTO Residuos VALUES(1,1,'Monitor','Prueba',1,55)");
                    antigua.Execute("INSERT INTO HistorialRecolectoresJornada VALUES(1,1,NULL,2,1,100,NULL)");
                    antigua.Execute("INSERT INTO EjecucionJornadas(JornadaId,InicioUtc,IniciadaPor) VALUES(1,120,2)");
                    antigua.Execute("INSERT INTO ResultadosParada VALUES(1,1,'Recogida',130,2,NULL,NULL),(1,2,'Recogida',131,2,NULL,NULL)");
                    antigua.Execute("UPDATE EjecucionJornadas SET FinUtc=140,FinalizadaPor=2 WHERE JornadaId=1");
                    antigua.Execute("CREATE INDEX IX_ResultadosParada_Solicitud ON Jornadas(Zona)");
                });
            }
            instancia = new EcoRutaDatabase(ruta);
            await RechazarAsync<SQLiteException>(() => instancia.GetConnectionAsync());
            using (var fallida = new SQLiteConnection(ruta))
            {
                Verificar(fallida.ExecuteScalar<int>("PRAGMA user_version") == 10 &&
                    fallida.ExecuteScalar<int>("SELECT COUNT(*) FROM sqlite_schema WHERE name='RespuestasCiudadanas'") == 0 &&
                    fallida.ExecuteScalar<int>("SELECT COUNT(*) FROM ResultadosParada") == 2, "El fallo revierte los cambios parciales de v11.");
                fallida.Execute("DROP INDEX IX_ResultadosParada_Solicitud");
            }
            var db = await instancia.GetConnectionAsync();
            Verificar(await db.ExecuteScalarAsync<int>("PRAGMA user_version") == 11 &&
                await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Sesiones") == 1 &&
                await db.ExecuteScalarAsync<string>("SELECT HuellaRuta FROM Jornadas WHERE Id=1") == "huella-v10" &&
                await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM JornadaSolicitudes WHERE Activa=1 AND OrdenRuta=1") == 1 &&
                await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Residuos WHERE SolicitudId=1 AND PesoEstimado=55") == 1 &&
                await db.ExecuteScalarAsync<string>("SELECT Estado FROM SeguimientoIntentos WHERE JornadaId=1 AND SolicitudId=1") == "Recogida pendiente de confirmación" &&
                await db.ExecuteScalarAsync<string>("SELECT TipoCaso FROM CasosRecogida WHERE JornadaId=1 AND SolicitudId=2") == "Recogida sin propietario" &&
                await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM pragma_foreign_key_check") == 0,
                "La migración conserva el intento, la reserva, el recorrido y las sesiones sin confirmar ninguna recogida.");
            await db.CloseAsync();
        }
        finally { File.Delete(ruta); }
    }

    internal static async Task VerificarServiciosAsync(string? gestor = null, string? claveGestor = null)
    {
        var auth = Autenticacion.Instancia;
        var jornadas = JornadaService.Instancia;
        var solicitudes = SolicitudService.Instancia;
        var db = await EcoRutaDatabase.Instance.GetConnectionAsync();
        string clave = Guid.NewGuid().ToString("N");
        const string propietario = "seguimiento-propietario@example.invalid", ajeno = "seguimiento-ajeno@example.invalid";
        const string recolector = "seguimiento-campo@example.invalid", otroRecolector = "seguimiento-campo-ajeno@example.invalid";
        const string municipio = "m-0101";
        if (gestor is null)
        {
            gestor = "seguimiento-gestor@example.invalid";
            claveGestor = clave;
            await auth.AprovisionarAsync(new("Gestor de pruebas", gestor, null), clave);
        }
        await auth.RegistrarAsync(new("Ciudadano de pruebas", propietario, "8095550100"), clave);
        await auth.RegistrarAsync(new("Ciudadano ajeno", ajeno, "8295550100"), clave);

        async Task EntrarAsync(string correo, string? credencial = null)
        {
            await auth.SalirAsync();
            Verificar((await auth.EntrarAsync(correo, credencial ?? clave, false)).Identidad is not null, "Acceso de la cuenta de prueba.");
        }

        await EntrarAsync(propietario);
        var ids = new List<int>();
        for (int i = 0; i < 4; i++)
        {
            var solicitud = new SolicitudRecoleccion { DireccionReferencia = "Lugar de prueba", Latitud = 18.5, Longitud = -70 };
            new DireccionTerritorial(municipio, null, "Sector de prueba").AplicarA(solicitud);
            Verificar(await solicitudes.GuardarSolicitudCompletaAsync(solicitud,
                [new ResiduoElectronico { Categoria = "Monitor", Descripcion = "Prueba", Cantidad = 2, PesoEstimado = 100 }], [], null),
                "Alta de una solicitud propia.");
            ids.Add(solicitud.Id);
        }
        int confirmada = ids[0], cuestionada = ids[1], incidencia = ids[2], cerrada = ids[3];
        await EntrarAsync(gestor, claveGestor);
        var antes = (await EstadisticasAmbientalesService.Instancia.ObtenerGestionAsync()).Panel;
        await auth.CrearRecolectorAsync(new("Recolector de seguimiento", recolector, null), clave);
        await auth.CrearRecolectorAsync(new("Recolector ajeno", otroRecolector, null), clave);
        int responsable = (await auth.RecolectoresAsync()).Single(r => r.Correo == recolector).Id;
        var fecha = DateTime.Today.AddDays(45);
        var primera = await jornadas.CrearMunicipalAsync(municipio, fecha, ids, responsable);
        int id = primera?.Id ?? throw new InvalidOperationException("La primera jornada debe poder programarse.");
        await jornadas.GenerarRutaAsync(id);
        string huella = await db.ExecuteScalarAsync<string>("SELECT HuellaRuta FROM Jornadas WHERE Id=?", id);
        await EntrarAsync(otroRecolector);
        Verificar(await jornadas.ObtenerConsultaCampoAsync(id) is null &&
            (await jornadas.ObtenerResumenPortadaCampoAsync()).Paradas == 0, "Un recolector ajeno no recibe ni puede consultar la jornada.");
        await EntrarAsync(recolector);
        Verificar(await jornadas.IniciarAsync(id) &&
            await jornadas.RegistrarResultadoAsync(id, confirmada) && await jornadas.RegistrarResultadoAsync(id, cuestionada) &&
            await jornadas.RegistrarResultadoAsync(id, incidencia, "Ciudadano ausente") &&
            await jornadas.RegistrarResultadoAsync(id, cerrada, "Problema de acceso"), "Registro de dos recogidas y dos incidencias.");
        await RechazarAsync<UnauthorizedAccessException>(() => SeguimientoRecogidaService.ResponderAsync(id, confirmada, true));
        await RechazarAsync<UnauthorizedAccessException>(() => SeguimientoRecogidaService.ResolverAsync(id, incidencia, true, "Prueba"));
        await EntrarAsync(ajeno);
        Verificar((await solicitudes.ObtenerVistaCiudadanaAsync(confirmada)).Count == 0 &&
            !await SeguimientoRecogidaService.ResponderAsync(id, confirmada, true), "El ciudadano ajeno no consulta ni responde.");
        await EntrarAsync(propietario);
        var dobles = await Task.WhenAll(Enumerable.Range(0, 2)
            .Select(_ => SeguimientoRecogidaService.ResponderAsync(id, confirmada, true)));
        Verificar(dobles.Count(x => x) == 1 &&
            !await SeguimientoRecogidaService.ResponderAsync(id, confirmada, false, "Ya confirmada") &&
            !await SeguimientoRecogidaService.ResponderAsync(id, cuestionada, false, " ") &&
            await SeguimientoRecogidaService.ResponderAsync(id, cuestionada, false, "Los equipos siguen aquí."), "Las respuestas son exclusivas y admiten una jornada en curso.");
        Verificar((await solicitudes.ObtenerVistaCiudadanaAsync(confirmada)).Single().EstadoVisual == "Completada" &&
            (await solicitudes.ObtenerVistaCiudadanaAsync(cuestionada)).Single().EstadoVisual == "En revisión", "El propietario ve el estado real.");
        await EntrarAsync(gestor, claveGestor);
        await RechazarAsync<UnauthorizedAccessException>(() => SeguimientoRecogidaService.ResponderAsync(id, cuestionada, true));
        Verificar(!await SeguimientoRecogidaService.ResolverAsync(id, incidencia, true, "Siguen pendientes.") &&
            !await SeguimientoRecogidaService.ResolverAsync(id, confirmada, true, "Ya confirmada."), "Una jornada en curso y una recogida confirmada impiden reprogramar.");
        var casos = await SeguimientoRecogidaService.ObtenerCasosAsync(1, null, "Inconformidad", false);
        Verificar(casos.Pagina.Registros.Any(c => c.SolicitudId == cuestionada), "El gestor puede buscar inconformidades pendientes.");
        await EntrarAsync(recolector);
        Verificar(await jornadas.FinalizarAsync(id), "La respuesta ciudadana no cambia el progreso histórico.");
        await EntrarAsync(gestor, claveGestor);
        Verificar(await SeguimientoRecogidaService.ResolverAsync(id, cuestionada, true, "Equipos pendientes verificados.") &&
            await SeguimientoRecogidaService.ResolverAsync(id, incidencia, true, "Equipos pendientes verificados.") &&
            await SeguimientoRecogidaService.ResolverAsync(id, cerrada, false, "Caso cerrado sin confirmación.") &&
            !await SeguimientoRecogidaService.ResolverAsync(id, cerrada, true, "Caso resuelto."), "Solo las resoluciones de reprogramación liberan su reserva.");
        await RechazarAsync<SQLiteException>(() => db.ExecuteAsync("UPDATE Solicitudes SET Latitud=20 WHERE Id=?", incidencia));
        await RechazarAsync<SQLiteException>(() => db.ExecuteAsync("DELETE FROM Residuos WHERE SolicitudId=?", incidencia));
        await RechazarAsync<SQLiteException>(() => solicitudes.EliminarAsync(confirmada));
        Verificar(await jornadas.CrearMunicipalAsync(municipio, fecha.AddDays(1), [confirmada], responsable) is null,
            "Una recogida confirmada no puede programarse de nuevo.");
        Verificar((await jornadas.ObtenerVistaMunicipalAsync(municipio))!.Solicitudes.Where(x => ids.Contains(x.Id))
            .Select(x => x.Id).ToHashSet().SetEquals([cuestionada, incidencia]), "La elegibilidad solo recupera intentos autorizados.");
        var repetibles = new[] { cuestionada, incidencia };
        var programaciones = await Task.WhenAll(jornadas.CrearMunicipalAsync(municipio, fecha.AddDays(1), repetibles, responsable),
            jornadas.CrearMunicipalAsync(municipio, fecha.AddDays(2), repetibles, responsable));
        var cancelada = programaciones.Single(j => j is not null)!;
        Verificar(await jornadas.CancelarAsync(cancelada.Id), "No se consume la autorización si se cancela antes de iniciar.");
        var segunda = await jornadas.CrearMunicipalAsync(municipio, fecha.AddDays(3), repetibles, responsable);
        int nuevoId = segunda?.Id ?? throw new InvalidOperationException("La autorización debe seguir vigente.");
        await EntrarAsync(recolector);
        Verificar(await jornadas.ObtenerConsultaCampoAsync(id) is { OrdenVigente: true, Resumen: { Paradas: 4, Unidades: 8 } } historial &&
            historial.EstadoParada(confirmada) == "Recogida confirmada" && historial.EstadoParada(incidencia) == "Incidencia resuelta" &&
            (await jornadas.ObtenerResumenPortadaCampoAsync()) is { Paradas: 2, Unidades: 4 },
            "El historial conserva el orden y la portada solo totaliza las unidades del intento activo.");
        Verificar(await jornadas.IniciarAsync(nuevoId) && await jornadas.RegistrarResultadoAsync(nuevoId, incidencia) &&
            await jornadas.RegistrarResultadoAsync(nuevoId, cuestionada) && await jornadas.FinalizarAsync(nuevoId), "El siguiente intento conserva su resultado independiente.");
        await EntrarAsync(propietario);
        Verificar(!await SeguimientoRecogidaService.ResponderAsync(id, cuestionada, true) &&
            await SeguimientoRecogidaService.ResponderAsync(nuevoId, cuestionada, true), "Una vista anterior no responde por el intento nuevo.");
        await db.CloseAsync();
        db = await EcoRutaDatabase.Instance.GetConnectionAsync();
        Verificar((await solicitudes.ObtenerVistaCiudadanaAsync(cuestionada)).Single().Intentos.Count == 3 &&
            await db.ExecuteScalarAsync<string>("SELECT HuellaRuta FROM Jornadas WHERE Id=?", id) == huella &&
            await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM pragma_foreign_key_check") == 0, "Se preserva el historial al reabrir.");
        await EntrarAsync(gestor, claveGestor);
        var despues = (await EstadisticasAmbientalesService.Instancia.ObtenerGestionAsync()).Panel;
        Verificar(despues.Indicadores.PesoVigente == antes.Indicadores.PesoVigente &&
            despues.Indicadores.RegistrosResiduos == antes.Indicadores.RegistrosResiduos &&
            despues.Indicadores.UnidadesEquipos == antes.Indicadores.UnidadesEquipos &&
            despues.Jornadas.Intentos == antes.Jornadas.Intentos + 6 && despues.Jornadas.Recogidas == antes.Jornadas.Recogidas + 4 &&
            despues.Jornadas.Confirmadas == antes.Jornadas.Confirmadas + 2 &&
            despues.Jornadas.IncidenciasResueltas == antes.Jornadas.IncidenciasResueltas + 2 &&
            despues.Jornadas.Inconformidades == antes.Jornadas.Inconformidades + 1 &&
            despues.Jornadas.Reprogramadas == antes.Jornadas.Reprogramadas + 2,
            "Las métricas cuentan intentos o solicitudes según su definición y conservan el peso registrado.");
        await auth.SalirAsync();
        Console.WriteLine("APROBADO: confirmación ciudadana, resolución, reprogramación, reservas, históricos y estadísticas.");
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
