using Microsoft.Maui.Storage;
using SQLite;

namespace ECORUTA_RAEE.Services;

internal sealed partial class EcoRutaDatabase
{
    private const int SchemaVersion = 11;
    private const string FileName = "ecoruta-raee.db3";
    private static readonly Lazy<EcoRutaDatabase> DefaultInstance =
        new(() => new EcoRutaDatabase(Path.Combine(FileSystem.AppDataDirectory, FileName)));

    private readonly string _databasePath;
    private readonly SemaphoreSlim _initializationGate = new(1, 1);
    private SQLiteAsyncConnection? _connection;

    public static EcoRutaDatabase Instance => DefaultInstance.Value;

    internal EcoRutaDatabase(string databasePath)
    {
        _databasePath = databasePath;
    }

    public async Task<SQLiteAsyncConnection> GetConnectionAsync(DiagnosticoArranque? diagnostico = null)
    {
        diagnostico?.Etapa("esperar-conexion-sqlite");
        await _initializationGate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_connection is not null)
                return _connection;

            var options = new SQLiteConnectionString(
                _databasePath,
                storeDateTimeAsTicks: true,
                postKeyAction: ConfigureConnection);
            var connection = new SQLiteAsyncConnection(options);

            diagnostico?.Etapa("cargar-catalogo");
            var catalogo = await ServicioTerritorial.Instancia.CargarAsync().ConfigureAwait(false);
            diagnostico?.Etapa("abrir-sqlite");
            await connection.RunInTransactionAsync(c =>
            {
                diagnostico?.Etapa("migrar-sqlite");
                ApplyMigrations(c, catalogo, diagnostico);
                diagnostico?.Etapa("confirmar-transaccion-sqlite");
            }).ConfigureAwait(false);
            _connection = connection;
            diagnostico?.Etapa("sqlite-listo");
            return _connection;
        }
        finally
        {
            _initializationGate.Release();
        }
    }

    private static void ConfigureConnection(SQLiteConnection connection)
    {
        // sqlite-net llama a esta acción al abrir cada conexión física.
        connection.Execute("PRAGMA foreign_keys = ON");
        if (connection.ExecuteScalar<int>("PRAGMA foreign_keys") != 1)
            throw new InvalidOperationException("SQLite no pudo habilitar las claves foráneas.");
        SolicitudService.RegistrarFiltrosSQLite(connection);
    }

    private static void ApplyMigrations(SQLiteConnection connection, CatalogoTerritorial catalogo, DiagnosticoArranque? diagnostico)
    {
        int version = connection.ExecuteScalar<int>("PRAGMA user_version");
        diagnostico?.Etapa($"sqlite-version-{version}");
        if (version > SchemaVersion)
            throw new InvalidOperationException("La base de datos pertenece a una versión más reciente de EcoRuta-RAEE.");

        if (version == 0)
        {
            diagnostico?.Etapa("migrar-a-v1");
            CreateInitialSchema(connection);
        }
        if (version < 2)
        {
            diagnostico?.Etapa("migrar-a-v2");
            CrearEsquemaJornadas(connection);
        }
        if (version < 3)
        {
            diagnostico?.Etapa("migrar-a-v3");
            CrearEsquemaRutas(connection);
        }
        if (version < 4)
        {
            diagnostico?.Etapa("migrar-a-v4");
            connection.Execute("ALTER TABLE Solicitudes ADD COLUMN SectorOtraZona TEXT");
            connection.Execute("PRAGMA user_version = 4");
        }
        if (version < 5)
        {
            diagnostico?.Etapa("migrar-a-v5");
            connection.Execute("ALTER TABLE Solicitudes ADD COLUMN NombreContacto TEXT");
            connection.Execute("ALTER TABLE Solicitudes ADD COLUMN TelefonoContacto TEXT");
            connection.Execute("PRAGMA user_version = 5");
        }
        if (version < 6)
        {
            diagnostico?.Etapa("migrar-a-v6");
            connection.Execute("""
                CREATE TABLE Usuarios (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Nombre TEXT NOT NULL CHECK (length(trim(Nombre)) > 0),
                    Correo TEXT NOT NULL UNIQUE CHECK (length(trim(Correo)) > 0 AND Correo = trim(Correo)),
                    Telefono TEXT,
                    Hash BLOB NOT NULL CHECK (length(Hash) = 32),
                    Salt BLOB NOT NULL CHECK (length(Salt) >= 16),
                    Iteraciones INTEGER NOT NULL CHECK (Iteraciones >= 600000),
                    VersionDerivacion INTEGER NOT NULL CHECK (VersionDerivacion = 1),
                    Rol TEXT NOT NULL CHECK (Rol IN ('Ciudadano', 'Gestor', 'Recolector')),
                    Activo INTEGER NOT NULL CHECK (Activo IN (0, 1)),
                    FechaCreacion INTEGER NOT NULL
                )
                """);
            connection.Execute("CREATE UNIQUE INDEX UX_Usuarios_GestorInicial ON Usuarios (Rol) WHERE Rol = 'Gestor'");
            connection.Execute("""
                CREATE TABLE Sesiones (
                    Huella BLOB PRIMARY KEY NOT NULL CHECK (length(Huella) = 32),
                    UsuarioId INTEGER NOT NULL REFERENCES Usuarios (Id) ON DELETE RESTRICT,
                    VenceUtc INTEGER NOT NULL,
                    RevocadaUtc INTEGER
                )
                """);
            connection.Execute("CREATE INDEX IX_Sesiones_UsuarioId ON Sesiones (UsuarioId)");
            connection.Execute("ALTER TABLE Solicitudes ADD COLUMN UsuarioId INTEGER REFERENCES Usuarios (Id) ON DELETE RESTRICT");
            connection.Execute("CREATE INDEX IX_Solicitudes_UsuarioId ON Solicitudes (UsuarioId)");
            connection.Execute("PRAGMA user_version = 6");
        }
        if (version < 7)
        {
            diagnostico?.Etapa("migrar-a-v7");
            connection.Execute("ALTER TABLE Solicitudes ADD COLUMN MunicipioTerritorialId TEXT");
            connection.Execute("ALTER TABLE Solicitudes ADD COLUMN DistritoMunicipalId TEXT");
            connection.Execute("ALTER TABLE Solicitudes ADD COLUMN SectorLocalidad TEXT");
            connection.Execute("""
                CREATE TRIGGER ImpedirTerritorioEnJornadaHistorica BEFORE INSERT ON JornadaSolicitudes
                WHEN EXISTS (SELECT 1 FROM Solicitudes WHERE Id = NEW.SolicitudId AND MunicipioTerritorialId IS NOT NULL)
                BEGIN
                    SELECT RAISE(ABORT, 'La programación territorial aún no está habilitada.');
                END
                """);
            connection.Execute("""
                CREATE TRIGGER ProtegerTerritorioSolicitudAsignada
                BEFORE UPDATE OF MunicipioTerritorialId, DistritoMunicipalId, SectorLocalidad ON Solicitudes
                WHEN (NEW.MunicipioTerritorialId IS NOT OLD.MunicipioTerritorialId
                   OR NEW.DistritoMunicipalId IS NOT OLD.DistritoMunicipalId OR NEW.SectorLocalidad IS NOT OLD.SectorLocalidad)
                 AND EXISTS (SELECT 1 FROM JornadaSolicitudes WHERE SolicitudId = OLD.Id AND Activa = 1)
                BEGIN
                    SELECT RAISE(ABORT, 'La solicitud está asignada a una jornada activa.');
                END
                """);
            connection.Execute("PRAGMA user_version = 7");
        }
        if (version < 8)
        {
            diagnostico?.Etapa("migrar-a-v8");
            CrearEsquemaJornadasTerritoriales(connection, catalogo);
        }
        if (version < 9)
        {
            diagnostico?.Etapa("migrar-a-v9");
            CrearEsquemaRecolectores(connection);
        }
        if (version < 10)
        {
            diagnostico?.Etapa("migrar-a-v10");
            CrearEsquemaEjecucion(connection);
        }
        if (version < 11)
        {
            diagnostico?.Etapa("migrar-a-v11");
            CrearEsquemaSeguimiento(connection);
        }
    }

    private static void CrearEsquemaJornadasTerritoriales(SQLiteConnection connection, CatalogoTerritorial catalogo)
    {
        connection.Execute("""
            CREATE TABLE TerritoriosJornada (
                Id TEXT PRIMARY KEY NOT NULL,
                MunicipioPadreId TEXT REFERENCES TerritoriosJornada(Id)
            )
            """);
        foreach (var municipio in catalogo.ObtenerProvincias().SelectMany(p => catalogo.ObtenerMunicipios(p.Id)))
        {
            connection.Execute("INSERT INTO TerritoriosJornada (Id) VALUES (?)", municipio.Id);
            foreach (var distrito in catalogo.ObtenerDistritosMunicipales(municipio.Id))
                connection.Execute("INSERT INTO TerritoriosJornada (Id, MunicipioPadreId) VALUES (?, ?)", distrito.Id, municipio.Id);
        }

        connection.Execute("ALTER TABLE Jornadas ADD COLUMN MunicipioTerritorialId TEXT REFERENCES TerritoriosJornada(Id)");
        connection.Execute("CREATE INDEX IX_Solicitudes_MunicipioTerritorialId ON Solicitudes(MunicipioTerritorialId)");
        connection.Execute("DROP TRIGGER ValidarAsignacionJornada");
        connection.Execute("DROP TRIGGER ImpedirTerritorioEnJornadaHistorica");
        connection.Execute("""
            CREATE TRIGGER ValidarAsignacionJornada BEFORE INSERT ON JornadaSolicitudes
            WHEN NEW.Activa <> 1 OR NOT EXISTS (
                SELECT 1 FROM Jornadas j JOIN Solicitudes s ON s.Id = NEW.SolicitudId
                WHERE j.Id = NEW.JornadaId AND j.Estado = 'Programada' AND s.Estado = 'Pendiente'
                AND (
                    (j.MunicipioTerritorialId IS NULL AND s.MunicipioTerritorialId IS NULL
                        AND trim(s.Zona) = j.Zona COLLATE NOCASE)
                    OR (j.MunicipioTerritorialId = s.MunicipioTerritorialId
                        AND s.Latitud BETWEEN -90 AND 90 AND s.Longitud BETWEEN -180 AND 180
                        AND length(trim(s.SectorLocalidad)) BETWEEN 1 AND 100
                        AND (s.DistritoMunicipalId IS NULL OR EXISTS (
                            SELECT 1 FROM TerritoriosJornada t
                            WHERE t.Id = s.DistritoMunicipalId AND t.MunicipioPadreId = j.MunicipioTerritorialId)))
                )
            )
            BEGIN
                SELECT RAISE(ABORT, 'La solicitud ya no cumple los criterios de la jornada.');
            END
            """);
        connection.Execute("""
            CREATE TRIGGER ValidarMunicipioJornada BEFORE INSERT ON Jornadas
            WHEN NEW.MunicipioTerritorialId IS NOT NULL AND NOT EXISTS (
                SELECT 1 FROM TerritoriosJornada WHERE Id = NEW.MunicipioTerritorialId AND MunicipioPadreId IS NULL)
            BEGIN
                SELECT RAISE(ABORT, 'La jornada requiere un municipio del catálogo.');
            END
            """);
        connection.Execute("""
            CREATE TRIGGER ProtegerMunicipioJornada BEFORE UPDATE OF MunicipioTerritorialId ON Jornadas
            WHEN NEW.MunicipioTerritorialId IS NOT OLD.MunicipioTerritorialId
            BEGIN
                SELECT RAISE(ABORT, 'No se puede cambiar el municipio de una jornada.');
            END
            """);
        connection.Execute("PRAGMA user_version = 8");
    }

    private static void CreateInitialSchema(SQLiteConnection connection)
    {
        connection.Execute("""
            CREATE TABLE Solicitudes (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                CodigoSolicitud TEXT NOT NULL COLLATE NOCASE CHECK (length(trim(CodigoSolicitud)) > 0),
                FechaRegistro INTEGER NOT NULL,
                Zona TEXT NOT NULL,
                DireccionReferencia TEXT NOT NULL,
                Latitud REAL,
                Longitud REAL,
                Estado TEXT NOT NULL,
                PesoTotalEstimado REAL NOT NULL
            )
            """);
        connection.Execute("""
            CREATE UNIQUE INDEX UX_Solicitudes_CodigoSolicitud ON Solicitudes (CodigoSolicitud)
            """);

        connection.Execute("""
            CREATE TABLE Residuos (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                SolicitudId INTEGER NOT NULL REFERENCES Solicitudes (Id) ON DELETE CASCADE,
                Categoria TEXT NOT NULL,
                Descripcion TEXT NOT NULL,
                Cantidad INTEGER NOT NULL,
                PesoEstimado REAL NOT NULL
            )
            """);
        connection.Execute("CREATE INDEX IX_Residuos_SolicitudId ON Residuos (SolicitudId)");

        // En la etapa 2 se reservará el número y se insertará la solicitud
        // en una sola transacción. El valor no se deriva de las solicitudes existentes.
        connection.Execute("""
            CREATE TABLE SecuenciaCodigoSolicitud (
                Id INTEGER PRIMARY KEY CHECK (Id = 1),
                UltimoNumero INTEGER NOT NULL CHECK (UltimoNumero >= 0)
            )
            """);
        connection.Execute("INSERT INTO SecuenciaCodigoSolicitud (Id, UltimoNumero) VALUES (1, 0)");
        connection.Execute("PRAGMA user_version = 1");
    }

    private static void CrearEsquemaJornadas(SQLiteConnection connection)
    {
        connection.Execute("""
            CREATE TABLE Jornadas (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Zona TEXT NOT NULL COLLATE NOCASE
                    CHECK (length(trim(Zona)) > 0 AND trim(Zona) <> 'Otra zona' COLLATE NOCASE),
                FechaCreacion INTEGER NOT NULL,
                FechaProgramada INTEGER NOT NULL,
                Estado TEXT NOT NULL CHECK (Estado IN ('Programada', 'Cancelada'))
            )
            """);
        connection.Execute("""
            CREATE TABLE JornadaSolicitudes (
                JornadaId INTEGER NOT NULL REFERENCES Jornadas(Id) ON DELETE CASCADE,
                SolicitudId INTEGER NOT NULL REFERENCES Solicitudes(Id) ON DELETE CASCADE,
                Activa INTEGER NOT NULL DEFAULT 1 CHECK (Activa IN (0, 1)),
                PRIMARY KEY (JornadaId, SolicitudId)
            )
            """);
        connection.Execute("""
            CREATE UNIQUE INDEX UX_JornadaSolicitudes_Activa ON JornadaSolicitudes(SolicitudId)
            WHERE Activa = 1
            """);
        connection.Execute("CREATE INDEX IX_JornadaSolicitudes_SolicitudId ON JornadaSolicitudes(SolicitudId)");
        connection.Execute("""
            CREATE TABLE ConfiguracionJornadas (
                Id INTEGER PRIMARY KEY CHECK (Id = 1),
                Cantidad INTEGER NOT NULL CHECK (Cantidad > 0),
                Peso REAL NOT NULL CHECK (Peso > 0)
            )
            """);
        connection.Execute("INSERT INTO ConfiguracionJornadas(Id, Cantidad, Peso) VALUES (1, 3, 50)");

        connection.Execute("""
            CREATE TRIGGER ValidarAsignacionJornada BEFORE INSERT ON JornadaSolicitudes
            WHEN NEW.Activa <> 1 OR NOT EXISTS (
                SELECT 1 FROM Jornadas j JOIN Solicitudes s ON s.Id = NEW.SolicitudId
                WHERE j.Id = NEW.JornadaId AND j.Estado = 'Programada' AND s.Estado = 'Pendiente'
                AND trim(s.Zona) = j.Zona COLLATE NOCASE
            )
            BEGIN
                SELECT RAISE(ABORT, 'La solicitud ya no cumple los criterios de la jornada.');
            END
            """);
        connection.Execute("""
            CREATE TRIGGER ProtegerAsignacionJornada
            BEFORE UPDATE OF JornadaId, SolicitudId, Activa ON JornadaSolicitudes
            WHEN NEW.JornadaId <> OLD.JornadaId OR NEW.SolicitudId <> OLD.SolicitudId
              OR (NEW.Activa <> OLD.Activa AND (
                  NEW.Activa <> 0 OR NOT EXISTS (
                      SELECT 1 FROM Jornadas WHERE Id = OLD.JornadaId AND Estado = 'Cancelada'
                  )
              ))
            BEGIN
                SELECT RAISE(ABORT, 'La asignación de la jornada no se puede modificar.');
            END
            """);
        connection.Execute("""
            CREATE TRIGGER ProtegerZonaSolicitudAsignada BEFORE UPDATE OF Zona ON Solicitudes
            WHEN trim(NEW.Zona) <> trim(OLD.Zona) COLLATE NOCASE
              AND EXISTS (SELECT 1 FROM JornadaSolicitudes WHERE SolicitudId = OLD.Id AND Activa = 1)
            BEGIN
                SELECT RAISE(ABORT, 'La solicitud está asignada a una jornada activa.');
            END
            """);
        connection.Execute("""
            CREATE TRIGGER ProtegerEstadoJornada BEFORE UPDATE OF Estado, Zona ON Jornadas
            WHEN NEW.Zona <> OLD.Zona COLLATE NOCASE
              OR (OLD.Estado = 'Cancelada' AND NEW.Estado <> OLD.Estado)
            BEGIN
                SELECT RAISE(ABORT, 'No se puede cambiar la zona ni reactivar una jornada cancelada.');
            END
            """);
        connection.Execute("""
            CREATE TRIGGER LiberarSolicitudesJornada AFTER UPDATE OF Estado ON Jornadas
            WHEN OLD.Estado = 'Programada' AND NEW.Estado = 'Cancelada'
            BEGIN
                UPDATE JornadaSolicitudes SET Activa = 0 WHERE JornadaId = NEW.Id AND Activa = 1;
            END
            """);
        connection.Execute("""
            CREATE TRIGGER CancelarJornadaVacia AFTER DELETE ON JornadaSolicitudes
            WHEN OLD.Activa = 1 AND NOT EXISTS (
                SELECT 1 FROM JornadaSolicitudes WHERE JornadaId = OLD.JornadaId AND Activa = 1
            )
            BEGIN
                UPDATE Jornadas SET Estado = 'Cancelada' WHERE Id = OLD.JornadaId AND Estado = 'Programada';
            END
            """);
        connection.Execute("PRAGMA user_version = 2");
    }

    private static void CrearEsquemaRutas(SQLiteConnection connection)
    {
        connection.Execute("ALTER TABLE Jornadas ADD COLUMN MetodoRuta INTEGER CHECK (MetodoRuta IN (1, 2))");
        connection.Execute("ALTER TABLE Jornadas ADD COLUMN HuellaRuta TEXT");
        connection.Execute("ALTER TABLE JornadaSolicitudes ADD COLUMN OrdenRuta INTEGER CHECK (OrdenRuta > 0)");
        connection.Execute("ALTER TABLE JornadaSolicitudes ADD COLUMN DistanciaRutaKm REAL CHECK (DistanciaRutaKm >= 0)");
        connection.Execute("""
            CREATE UNIQUE INDEX UX_JornadaSolicitudes_OrdenRuta
            ON JornadaSolicitudes(JornadaId, OrdenRuta) WHERE OrdenRuta IS NOT NULL
            """);
        connection.Execute("PRAGMA user_version = 3");
    }
}
