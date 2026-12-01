using System.Diagnostics;
using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;
using SQLite;

internal static class PruebasPaginacion
{
    internal static async Task EjecutarAsync(bool medir, bool conservar = false)
    {
        string carpeta = Path.Combine(Path.GetTempPath(), "ecoruta-paginacion-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(carpeta);
        Console.WriteLine($"Bases temporales de paginación: {carpeta}");
        try
        {
            foreach (int cantidad in new[] { 0, 1, 19, 20, 21, 100, 1_000, 5_000 })
            {
                string ruta = Path.Combine(carpeta, $"solicitudes-{cantidad}.db3");
                try
                {
                    var db = await new EcoRutaDatabase(ruta).GetConnectionAsync();
                    try
                    {
                        await db.RunInTransactionAsync(c => Sembrar(c, cantidad));
                        await db.RunInTransactionAsync(c => VerificarPaginas(c, cantidad, medir));
                    }
                    finally { await db.CloseAsync(); }
                    if (cantidad == 21)
                        await VerificarReaperturaAsync(ruta);
                }
                finally
                {
                    if (!conservar)
                        foreach (var sufijo in new[] { "", "-wal", "-shm", "-journal" })
                            File.Delete(ruta + sufijo);
                }
            }
        }
        finally
        {
            if (!conservar)
                Directory.Delete(carpeta);
        }
    }

    private static async Task VerificarReaperturaAsync(string ruta)
    {
        var reabierta = await new EcoRutaDatabase(ruta).GetConnectionAsync();
        try
        {
            await reabierta.RunInTransactionAsync(c =>
            {
                Verificar(c.ExecuteScalar<int>("PRAGMA user_version") == 8 &&
                    c.ExecuteScalar<int>("PRAGMA foreign_keys") == 1 &&
                    c.ExecuteScalar<int>("SELECT COUNT(*) FROM pragma_foreign_key_check") == 0 &&
                    c.ExecuteScalar<string>("PRAGMA integrity_check") == "ok",
                    "La reapertura conserva SQLite v8 y vuelve a habilitar las claves foráneas.");
                var gestion = SolicitudService.LeerPaginaGestion(c, 2, "pantoja", FiltroGestion.Disponibles);
                var ciudadana = SolicitudService.LeerPaginaCiudadana(c, 1, 2, "pantoja");
                Verificar(gestion is { Numero: 1, Total: 20 } && ciudadana is { Numero: 1, Total: 20 } &&
                    ciudadana.Registros.All(fila => fila is { Registros: 2, Unidades: 3 }) &&
                    c.ExecuteScalar<int>("SELECT COUNT(*) FROM Residuos WHERE SolicitudId = 1") == 0,
                    "Los filtros SQLite se registran al reabrir y la baja con cascada sigue persistida.");
            });
        }
        finally { await reabierta.CloseAsync(); }
    }

    private static void Sembrar(SQLiteConnection c, int cantidad)
    {
        for (int id = 1; id <= 2; id++)
            c.Insert(new Usuario
            {
                Nombre = $"Cuenta de prueba {id}", Correo = $"cuenta{id}@example.invalid",
                Hash = new byte[32], Salt = new byte[24], Iteraciones = 600_000, VersionDerivacion = 1,
                Rol = "Ciudadano", Activo = true, FechaCreacion = new DateTime(2026, 1, 1)
            });

        for (int i = 1; i <= cantidad; i++)
        {
            var fila = new SolicitudRecoleccion
            {
                UsuarioId = 1, CodigoSolicitud = $"SOL-{i:0000}", Zona = "Pantoja",
                FechaRegistro = new DateTime(2026, 2, 1),
                DireccionReferencia = i == 1 ? "Cruce de ÁGUILA %_" : $"Referencia de prueba #{i}",
                Latitud = 18.5, Longitud = -70, PesoTotalEstimado = 20
            };
            c.Insert(fila);
            c.Insert(new ResiduoElectronico { SolicitudId = fila.Id, Categoria = "Monitor", Descripcion = "Fila A temporal", Cantidad = 1, PesoEstimado = 12 });
            c.Insert(new ResiduoElectronico { SolicitudId = fila.Id, Categoria = "Computadora", Descripcion = "Fila B temporal", Cantidad = 2, PesoEstimado = 8 });
        }
    }

    private static void VerificarPaginas(SQLiteConnection c, int cantidad, bool medir)
    {
        var primeraGestion = ConTrazas(c, () => SolicitudService.LeerPaginaGestion(c, 1, "", FiltroGestion.Todas), out var sqlGestion);
        var primeraCiudadana = ConTrazas(c, () => SolicitudService.LeerPaginaCiudadana(c, 1, 1, ""), out var sqlCiudadana);
        int paginas = (cantidad + 19) / 20;
        Verificar(primeraGestion.Total == cantidad && primeraCiudadana.Total == cantidad &&
            primeraGestion.Numero == 1 && primeraCiudadana.Numero == 1 &&
            primeraGestion.TotalPaginas == paginas && primeraCiudadana.TotalPaginas == paginas &&
            primeraGestion.Registros.Count == Math.Min(20, cantidad) && primeraCiudadana.Registros.Count == Math.Min(20, cantidad) &&
            !primeraGestion.HayAnterior && primeraGestion.HaySiguiente == (cantidad > 20),
            "El conteo y los controles corresponden a la primera página.");
        int consultasEsperadas = cantidad == 0 ? 1 : 3;
        Verificar(sqlGestion.Length == consultasEsperadas && sqlCiudadana.Length == consultasEsperadas &&
            sqlGestion.Count(sql => sql.Contains("FROM Residuos", StringComparison.Ordinal)) == (cantidad == 0 ? 0 : 1) &&
            sqlCiudadana.Count(sql => sql.Contains("FROM Residuos", StringComparison.Ordinal)) == (cantidad == 0 ? 0 : 1),
            "Debe haber una consulta de conteo y, si hay filas, una de página y una consulta de equipo por lote.");

        var ultima = SolicitudService.LeerPaginaGestion(c, int.MaxValue, "", FiltroGestion.Todas);
        Verificar(ultima.Numero == Math.Max(1, paginas) && !ultima.HaySiguiente &&
            ultima.HayAnterior == (paginas > 1) && ultima.Registros.Count == (cantidad > 0 ? (cantidad - 1) % 20 + 1 : 0),
            "Una página solicitada fuera del rango termina en la última página válida.");
        var esperados = Enumerable.Range(1, cantidad).Reverse().ToArray();
        var ids = Enumerable.Range(1, paginas).SelectMany(pagina =>
            SolicitudService.LeerPaginaGestion(c, pagina, "", FiltroGestion.Todas).Registros.Select(s => s.Id)).ToArray();
        Verificar(ids.SequenceEqual(esperados), "Con fechas iguales, Id descendente evita saltos o duplicados entre páginas.");

        var portada = SolicitudService.LeerPortadaCiudadana(c, 1);
        Verificar(portada.Total == cantidad && portada.Peso == 20d * cantidad &&
            portada.Recientes.Select(fila => fila.Solicitud.Id).SequenceEqual(esperados.Take(3)) &&
            primeraCiudadana.Registros.All(fila => fila is { Registros: 2, Unidades: 3, Solicitud.PesoTotalEstimado: 20 }) &&
            primeraGestion.Registros.All(fila => fila.Unidades == 3 && fila.PesoTotalEstimado == 20),
            "El peso vigente se suma una vez y los equipos se distinguen de las unidades.");

        if (cantidad > 20)
        {
            var buscada = SolicitudService.LeerPaginaGestion(c, 2, "águila %_", FiltroGestion.Disponibles);
            Verificar(buscada.Numero == 1 && buscada.Total == 1 && buscada.Registros.Single().Id == 1 &&
                SolicitudService.LeerPaginaCiudadana(c, 1, 1, "águila %_").Registros.Single().Solicitud.Id == 1 &&
                SolicitudService.LeerPaginaGestion(c, 1, "aguila", FiltroGestion.Todas).Total == 0 &&
                SolicitudService.LeerPaginaGestion(c, 1, "' OR 1=1 --", FiltroGestion.Todas).Total == 0 &&
                SolicitudService.LeerPaginaGestion(c, 1, "lista para recogida", FiltroGestion.Disponibles).Total == cantidad,
                "La búsqueda ignora mayúsculas Unicode, conserva los acentos y trata comodines y SQL como texto.");
        }

        if (cantidad == 21)
        {
            c.Execute("DELETE FROM Solicitudes WHERE Id = 1");
            var ajustada = SolicitudService.LeerPaginaGestion(c, ultima.Numero, "", FiltroGestion.Todas);
            Verificar(ajustada.Numero == 1 && ajustada.Total == 20 && ajustada.Registros.Count == 20 &&
                SolicitudService.LeerPaginaCiudadana(c, 1, 2, "").Numero == 1 &&
                c.ExecuteScalar<int>("SELECT COUNT(*) FROM Residuos WHERE SolicitudId = 1") == 0,
                "Eliminar la única fila de una página vuelve a la última válida y respeta la cascada.");
        }
        if (cantidad == 5_000)
            VerificarCambiosYAislamiento(c);
        if (medir && cantidad >= 100)
        {
            Medir(c, cantidad, "gestor con filtro y búsqueda", () =>
                SolicitudService.LeerPaginaGestion(c, paginas / 2, "referencia", FiltroGestion.Disponibles));
            Medir(c, cantidad, "ciudadano, última página", () =>
                SolicitudService.LeerPaginaCiudadana(c, 1, paginas, ""));
        }
        Console.WriteLine($"Paginación verificada con {cantidad} solicitudes iniciales.");
    }

    private static void VerificarCambiosYAislamiento(SQLiteConnection c)
    {
        c.Insert(new SolicitudRecoleccion
        {
            UsuarioId = 2, CodigoSolicitud = "SOL-9000", Zona = "Pantoja",
            DireccionReferencia = "Cruce de ÁGUILA %_", PesoTotalEstimado = 30
        });
        c.Execute("UPDATE Solicitudes SET Latitud = NULL, Longitud = NULL, DireccionReferencia = ? WHERE Id = 1",
            "Referencia actualizada ÁGUILA");
        c.Execute("UPDATE Solicitudes SET Zona = 'Otra zona', SectorOtraZona = 'Sector temporal' WHERE Id = 2");
        var jornada = new JornadaRecoleccion { Zona = "Pantoja", FechaCreacion = new DateTime(2026, 2, 2), FechaProgramada = new DateTime(2026, 2, 3) };
        c.Insert(jornada);
        c.Execute("INSERT INTO JornadaSolicitudes(JornadaId, SolicitudId, Activa) VALUES(?, 3, 1)", jornada.Id);
        Verificar(SolicitudService.LeerPaginaGestion(c, 1, "actualizada águila", FiltroGestion.SinUbicacion).Registros.Single().Id == 1 &&
            SolicitudService.LeerPaginaGestion(c, 1, "sector temporal", FiltroGestion.OtraZona).Registros.Single().Id == 2 &&
            SolicitudService.LeerPaginaGestion(c, 1, "SOL-0003", FiltroGestion.ProgramadasSinTelefono).Registros.Single().FechaProgramada == jornada.FechaProgramada &&
            SolicitudService.LeerPaginaCiudadana(c, 1, 1, "SOL-0003").Registros.Single().FechaProgramada == jornada.FechaProgramada,
            "Mantiene la coherencia entre búsqueda, cambios de ubicación, zona, fecha y asignación.");
        Verificar(SolicitudService.LeerPaginaCiudadana(c, 1, 1, "SOL-9000").Total == 0 &&
            SolicitudService.LeerPaginaCiudadana(c, 2, 1, "águila").Registros.Single().Solicitud.CodigoSolicitud == "SOL-9000" &&
            SolicitudService.LeerPortadaCiudadana(c, 1) is { Total: 5_000, Peso: 100_000 } &&
            SolicitudService.LeerPaginaGestion(c, 1, "águila", FiltroGestion.SinUbicacion).Total == 2,
            "El propietario se aplica al listado, conteo y portada, mientras el gestor conserva todos los registros.");
    }

    private static T ConTrazas<T>(SQLiteConnection c, Func<T> consulta, out string[] sentencias)
    {
        var trazas = new List<string>();
        var anterior = c.Tracer;
        bool trazaActiva = c.Trace;
        try
        {
            c.Tracer = trazas.Add;
            c.Trace = true;
            return consulta();
        }
        finally
        {
            c.Trace = trazaActiva;
            c.Tracer = anterior;
            sentencias = trazas.Where(t => t.StartsWith("Executing Query:", StringComparison.Ordinal)).ToArray();
        }
    }

    private static void Medir<T>(SQLiteConnection c, int cantidad, string etiqueta, Func<T> consulta)
    {
        ConTrazas(c, consulta, out var sentencias);
        for (int i = 0; i < 3; i++)
            consulta();
        var ms = new double[25];
        for (int i = 0; i < ms.Length; i++)
        {
            long inicio = Stopwatch.GetTimestamp();
            consulta();
            ms[i] = Stopwatch.GetElapsedTime(inicio).TotalMilliseconds;
        }
        Array.Sort(ms);
        Console.WriteLine($"{cantidad,5} · {etiqueta} · mediana {ms[12]:F3} ms · p95 {ms[23]:F3} ms · {sentencias.Length} consultas · SQLite {c.LibVersionNumber}");
    }

    private static void Verificar(bool condicion, string mensaje)
    {
        if (!condicion)
            throw new InvalidOperationException(mensaje);
    }
}
