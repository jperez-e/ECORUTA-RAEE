using SQLite;

namespace ECORUTA_RAEE.Services;

internal sealed partial class EcoRutaDatabase
{
    private static void CrearEsquemaEjecucion(SQLiteConnection c)
    {
        c.Execute("""
            CREATE TABLE EjecucionJornadas (
                JornadaId INTEGER PRIMARY KEY REFERENCES Jornadas(Id) ON DELETE RESTRICT,
                InicioUtc INTEGER NOT NULL CHECK (InicioUtc > 0),
                IniciadaPor INTEGER NOT NULL REFERENCES Usuarios(Id) ON DELETE RESTRICT,
                FinUtc INTEGER,
                FinalizadaPor INTEGER REFERENCES Usuarios(Id) ON DELETE RESTRICT,
                CHECK ((FinUtc IS NULL AND FinalizadaPor IS NULL) OR
                       (FinUtc IS NOT NULL AND FinUtc >= InicioUtc AND FinalizadaPor IS NOT NULL AND FinalizadaPor = IniciadaPor))
            )
            """);
        c.Execute("CREATE UNIQUE INDEX UX_Ejecucion_EnCurso ON EjecucionJornadas(IniciadaPor) WHERE FinUtc IS NULL");
        c.Execute("""
            CREATE TABLE ResultadosParada (
                JornadaId INTEGER NOT NULL, SolicitudId INTEGER NOT NULL,
                Tipo TEXT NOT NULL CHECK (Tipo IN ('Recogida','Incidencia')),
                FechaUtc INTEGER NOT NULL CHECK (FechaUtc > 0),
                RecolectorId INTEGER NOT NULL REFERENCES Usuarios(Id) ON DELETE RESTRICT,
                Motivo TEXT, Observaciones TEXT CHECK (Observaciones IS NULL OR length(Observaciones) <= 500),
                PRIMARY KEY (JornadaId, SolicitudId),
                FOREIGN KEY (JornadaId, SolicitudId) REFERENCES JornadaSolicitudes(JornadaId,SolicitudId) ON DELETE RESTRICT,
                CHECK ((Tipo = 'Recogida' AND Motivo IS NULL AND Observaciones IS NULL) OR
                       (Tipo = 'Incidencia' AND Motivo IS NOT NULL AND Motivo IN
                         ('Ciudadano ausente','Ubicación incorrecta o inaccesible','Equipos no disponibles',
                          'Ciudadano solicita reprogramación','Problema de acceso','Otro motivo') AND
                        (Motivo <> 'Otro motivo' OR COALESCE(length(trim(Observaciones)),0) > 0)))
            )
            """);
        c.Execute("""
            CREATE VIEW JornadasOperativas AS
            SELECT j.Id,j.Zona,j.FechaCreacion,j.FechaProgramada,j.MunicipioTerritorialId,j.HuellaRuta,j.MetodoRuta,
                   CASE WHEN e.FinUtc IS NOT NULL THEN 'Finalizada' WHEN e.JornadaId IS NOT NULL THEN 'En curso' ELSE j.Estado END AS Estado,
                   e.InicioUtc,e.FinUtc
            FROM Jornadas j LEFT JOIN EjecucionJornadas e ON e.JornadaId=j.Id
            """);
        c.Execute("""
            CREATE VIEW EventosEjecucionJornada AS
            SELECT JornadaId, NULL AS SolicitudId, 'Inicio' AS Tipo, InicioUtc AS FechaUtc,
                   IniciadaPor AS RecolectorId, NULL AS Motivo, NULL AS Observaciones FROM EjecucionJornadas
            UNION ALL SELECT JornadaId,SolicitudId,Tipo,FechaUtc,RecolectorId,Motivo,Observaciones FROM ResultadosParada
            UNION ALL SELECT JornadaId,NULL,'Finalización',FinUtc,FinalizadaPor,NULL,NULL
                      FROM EjecucionJornadas WHERE FinUtc IS NOT NULL
            """);
        c.Execute("""
            CREATE TRIGGER ValidarInicioJornada BEFORE INSERT ON EjecucionJornadas
            WHEN NEW.FinUtc IS NOT NULL OR EXISTS (
                SELECT 1 FROM EjecucionJornadas e WHERE e.JornadaId=NEW.JornadaId OR
                    (e.IniciadaPor=NEW.IniciadaPor AND e.FinUtc IS NULL))
              OR NOT EXISTS (
                SELECT 1 FROM Jornadas j JOIN RecolectorJornadaVigente a ON a.JornadaId=j.Id
                JOIN Usuarios u ON u.Id=a.RecolectorId
                WHERE j.Id=NEW.JornadaId AND j.Estado='Programada'
                  AND u.Id=NEW.IniciadaPor AND u.Rol='Recolector' AND u.Activo=1
                  AND EXISTS (SELECT 1 FROM JornadaSolicitudes p WHERE p.JornadaId=j.Id AND p.Activa=1))
            BEGIN SELECT RAISE(ABORT,'Inicio de jornada incompatible.'); END
            """);
        c.Execute("""
            CREATE TRIGGER ValidarFinJornada BEFORE UPDATE ON EjecucionJornadas
            WHEN OLD.FinUtc IS NOT NULL OR NEW.FinUtc IS NULL OR NEW.JornadaId<>OLD.JornadaId
              OR NEW.InicioUtc<>OLD.InicioUtc OR NEW.IniciadaPor<>OLD.IniciadaPor OR NOT EXISTS (
                  SELECT 1 FROM RecolectorJornadaVigente a JOIN Usuarios u ON u.Id=a.RecolectorId
                  WHERE a.JornadaId=OLD.JornadaId AND u.Id=NEW.FinalizadaPor AND u.Rol='Recolector' AND u.Activo=1)
              OR EXISTS (SELECT 1 FROM JornadaSolicitudes p LEFT JOIN ResultadosParada r
                   ON r.JornadaId=p.JornadaId AND r.SolicitudId=p.SolicitudId
                   WHERE p.JornadaId=OLD.JornadaId AND p.Activa=1 AND (r.SolicitudId IS NULL OR r.FechaUtc>NEW.FinUtc))
            BEGIN SELECT RAISE(ABORT,'Finalización de jornada incompatible.'); END
            """);
        c.Execute("""
            CREATE TRIGGER ValidarResultadoParada BEFORE INSERT ON ResultadosParada
            WHEN EXISTS (SELECT 1 FROM ResultadosParada r WHERE r.JornadaId=NEW.JornadaId AND r.SolicitudId=NEW.SolicitudId)
              OR NOT EXISTS (
                SELECT 1 FROM EjecucionJornadas e JOIN JornadaSolicitudes p ON p.JornadaId=e.JornadaId
                JOIN RecolectorJornadaVigente a ON a.JornadaId=e.JornadaId JOIN Usuarios u ON u.Id=a.RecolectorId
                WHERE e.JornadaId=NEW.JornadaId AND e.FinUtc IS NULL AND NEW.FechaUtc>=e.InicioUtc
                  AND p.SolicitudId=NEW.SolicitudId AND p.Activa=1
                  AND u.Id=NEW.RecolectorId AND u.Rol='Recolector' AND u.Activo=1)
            BEGIN SELECT RAISE(ABORT,'Resultado de parada incompatible.'); END
            """);
        ProtegerEjecucion(c);
        c.Execute("PRAGMA user_version = 10");
    }

    private static void ProtegerEjecucion(SQLiteConnection c)
    {
        foreach (var (tabla, eventos, jornada) in new[]
        {
            ("Jornadas", new[] { "UPDATE", "DELETE" }, "OLD.Id"),
            ("JornadaSolicitudes", new[] { "INSERT", "UPDATE", "DELETE" }, "{fila}.JornadaId"),
            ("HistorialRecolectoresJornada", new[] { "INSERT" }, "NEW.JornadaId")
        })
        foreach (var evento in eventos)
        {
            string claves = tabla == "JornadaSolicitudes" && evento == "UPDATE" ? "OLD.JornadaId,NEW.JornadaId"
                : jornada.Replace("{fila}", evento == "INSERT" ? "NEW" : "OLD");
            CrearProteccion(c, tabla, evento, $"EXISTS (SELECT 1 FROM EjecucionJornadas WHERE JornadaId IN ({claves}))");
        }

        ProtegerDatosSolicitudes(c, conservarHistoricos: false);
        CrearProteccion(c, "EjecucionJornadas", "DELETE", "1");
        CrearProteccion(c, "ResultadosParada", "UPDATE", "1");
        CrearProteccion(c, "ResultadosParada", "DELETE", "1");
        c.Execute("DROP TRIGGER ProtegerCuentaRecolectorAsignado");
        c.Execute("""
            CREATE TRIGGER ProtegerCuentaRecolectorAsignado BEFORE UPDATE OF Activo,Rol ON Usuarios
            WHEN (NEW.Activo<>1 OR NEW.Rol<>'Recolector') AND EXISTS (
              SELECT 1 FROM RecolectorJornadaVigente a JOIN JornadasOperativas j ON j.Id=a.JornadaId
              WHERE a.RecolectorId=OLD.Id AND j.Estado IN ('Programada','En curso'))
            BEGIN SELECT RAISE(ABORT,'El recolector tiene jornadas programadas o en curso.'); END
            """);
    }

    internal static void ProtegerDatosSolicitudes(SQLiteConnection c, bool conservarHistoricos)
    {
        foreach (var tabla in new[] { "Solicitudes", "Residuos" })
        foreach (var evento in tabla == "Solicitudes" ? new[] { "UPDATE", "DELETE" } : new[] { "INSERT", "UPDATE", "DELETE" })
        {
            string columna = tabla == "Solicitudes" ? "Id" : "SolicitudId";
            string claves = evento == "UPDATE" ? $"OLD.{columna},NEW.{columna}"
                : $"{(evento == "INSERT" ? "NEW" : "OLD")}.{columna}";
            string reserva = conservarHistoricos ? "" : "p.Activa=1 AND ";
            c.Execute($"DROP TRIGGER IF EXISTS ProtegerEjecucion_{tabla}_{evento}");
            CrearProteccion(c, tabla, evento, $"""
                EXISTS (SELECT 1 FROM JornadaSolicitudes p JOIN EjecucionJornadas e ON e.JornadaId=p.JornadaId
                        WHERE {reserva}p.SolicitudId IN ({claves}))
                """);
        }
    }

    internal static void CrearProteccion(SQLiteConnection c, string tabla, string evento, string condicion) =>
        c.Execute($"""
            CREATE TRIGGER ProtegerEjecucion_{tabla}_{evento} BEFORE {evento} ON {tabla}
            WHEN {condicion}
            BEGIN SELECT RAISE(ABORT,'Los datos de una jornada ejecutada quedan protegidos.'); END
            """);
}
