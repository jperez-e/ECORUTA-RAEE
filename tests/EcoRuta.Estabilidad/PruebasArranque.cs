using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;
using SQLite;

internal static class PruebasArranque
{
    internal static async Task EjecutarAsync()
    {
        var carpeta = Directory.CreateTempSubdirectory("ecoruta-arranque-");
        try
        {
            await VerificarInstalacionAsync(Path.Combine(carpeta.FullName, "nueva.db3"));
            await VerificarReintentoAsync(carpeta.FullName);
            await VerificarReintentoCatalogoAsync();
        }
        finally { carpeta.Delete(recursive: true); }

        Console.WriteLine("APROBADO: arranque desde cero, primer gestor, concurrencia, reapertura y recuperación.");
    }

    private static async Task VerificarInstalacionAsync(string ruta)
    {
        Verificar(!File.Exists(ruta), "La base de prueba debe partir sin archivo.");
        var baseNueva = new EcoRutaDatabase(ruta);
        var auth = new Autenticacion(baseNueva, TimeProvider.System);
        Verificar(await auth.RestaurarAsync(null) is null && !File.Exists(ruta),
            "Sin token recordado no se debe abrir SQLite ni iniciar sesión.");

        var aperturas = await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(_ => Task.Run(() => baseNueva.GetConnectionAsync())));
        var db = aperturas[0];
        try
        {
            Verificar(aperturas.All(c => ReferenceEquals(db, c)), "Las aperturas concurrentes deben compartir una sola conexión asíncrona.");
            Verificar(File.Exists(ruta) && await db.ExecuteScalarAsync<int>("PRAGMA user_version") == 11 &&
                await db.ExecuteScalarAsync<int>("PRAGMA foreign_keys") == 1, "El arranque limpio debe dejar SQLite v11 con claves foráneas.");
            Verificar(await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM TerritoriosJornada") == 393,
                "El arranque limpio debe poblar los municipios y distritos del catálogo.");
            Verificar(await auth.RequiereGestorAsync() &&
                await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Usuarios") == 0,
                "El acceso inicial debe esperar la creación explícita de la cuenta.");

            string clave = Guid.NewGuid().ToString("N");
            var datos = new DatosCuenta("Gestor de prueba", "arranque@example.invalid", null);
            await auth.AprovisionarAsync(datos, clave);
            Verificar(!await auth.RequiereGestorAsync() &&
                await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Usuarios WHERE Rol = 'Gestor'") == 1 &&
                await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Sesiones") == 0, "Crear el gestor inicial no debe crear una sesión.");

            await db.RunInTransactionAsync(c =>
            {
                c.Execute("""
                    INSERT INTO Solicitudes (Id,CodigoSolicitud,FechaRegistro,Zona,DireccionReferencia,Estado,PesoTotalEstimado)
                    VALUES (1,'SOL-0023',1,'Herrera','Referencia de prueba','Pendiente',7)
                    """);
                c.Execute("INSERT INTO Residuos (SolicitudId,Categoria,Descripcion,Cantidad,PesoEstimado) VALUES (1,'Monitor','Prueba',2,7)");
                c.Execute("UPDATE SecuenciaCodigoSolicitud SET UltimoNumero = 23");
            });
        }
        finally { await db.CloseAsync(); }

        var baseExistente = new EcoRutaDatabase(ruta);
        var authReabierta = new Autenticacion(baseExistente, TimeProvider.System);
        var reabierta = await baseExistente.GetConnectionAsync();
        try
        {
            Verificar(!await authReabierta.RequiereGestorAsync() && await authReabierta.RestaurarAsync(null) is null,
                "Una instalación con gestor y sin token debe quedar lista para el login.");
            Verificar(await reabierta.ExecuteScalarAsync<int>("PRAGMA user_version") == 11 &&
                await reabierta.ExecuteScalarAsync<int>("SELECT UltimoNumero FROM SecuenciaCodigoSolicitud") == 23 &&
                await reabierta.ExecuteScalarAsync<int>("""
                    SELECT COUNT(*) FROM Solicitudes s JOIN Residuos r ON r.SolicitudId = s.Id
                    WHERE s.CodigoSolicitud = 'SOL-0023' AND s.PesoTotalEstimado = 7 AND r.Cantidad = 2
                    """) == 1, "Reabrir una base v11 debe conservar solicitud, equipos y secuencia.");
        }
        finally { await reabierta.CloseAsync(); }
    }

    private static async Task VerificarReintentoAsync(string directorio)
    {
        string ausente = Path.Combine(directorio, "pendiente");
        var database = new EcoRutaDatabase(Path.Combine(ausente, "nueva.db3"));
        bool fallo = false;
        try { await database.GetConnectionAsync(); }
        catch (SQLiteException) { fallo = true; }
        Verificar(fallo, "Una carpeta inexistente debe provocar un error al abrir SQLite.");

        Directory.CreateDirectory(ausente);
        var db = await database.GetConnectionAsync().WaitAsync(TimeSpan.FromSeconds(10));
        try
        {
            Verificar(await db.ExecuteScalarAsync<int>("PRAGMA user_version") == 11 &&
                await new Autenticacion(database, TimeProvider.System).RequiereGestorAsync(),
                "Tras fallar la apertura, el mismo servicio debe poder inicializar una base nueva.");
        }
        finally { await db.CloseAsync(); }
    }

    private static async Task VerificarReintentoCatalogoAsync()
    {
        int aperturas = 0;
        var servicio = new ServicioTerritorial(() => ++aperturas == 1
            ? Task.FromException<Stream>(new IOException("Fallo transitorio de prueba."))
            : Microsoft.Maui.Storage.FileSystem.OpenAppPackageFileAsync(ServicioTerritorial.RutaPaquete));
        bool fallo = false;
        try { await servicio.CargarAsync(); }
        catch (IOException) { fallo = true; }
        Verificar(fallo && servicio.CatalogoCargado is null, "Una apertura fallida no debe publicar el catálogo.");
        var catalogo = await servicio.CargarAsync();
        Verificar(aperturas == 2 && ReferenceEquals(catalogo, await servicio.CargarAsync()),
            "El catálogo debe admitir reintento y conservar la carga que sí se completó.");
    }

    private static void Verificar(bool condicion, string mensaje)
    {
        if (!condicion)
            throw new InvalidOperationException(mensaje);
    }
}
