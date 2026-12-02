using SQLite;

namespace ECORUTA_RAEE.Services;

internal sealed partial class EcoRutaDatabase
{
    private const string LiberacionAutorizada = """
        OLD.Activa=1 AND NEW.Activa=0 AND NEW.JornadaId=OLD.JornadaId AND NEW.SolicitudId=OLD.SolicitudId
        AND NEW.OrdenRuta IS OLD.OrdenRuta AND NEW.DistanciaRutaKm IS OLD.DistanciaRutaKm
        AND EXISTS (SELECT 1 FROM ResolucionesParada z JOIN EjecucionJornadas e ON e.JornadaId=z.JornadaId
                    WHERE z.JornadaId=OLD.JornadaId AND z.SolicitudId=OLD.SolicitudId
                      AND z.Tipo='Reprogramar' AND e.FinUtc IS NOT NULL)
        """;

    private static void CrearEsquemaSeguimiento(SQLiteConnection c)
    {
        c.Execute("""
            CREATE TABLE RespuestasCiudadanas (
                JornadaId INTEGER NOT NULL, SolicitudId INTEGER NOT NULL,
                CiudadanoId INTEGER NOT NULL REFERENCES Usuarios(Id) ON DELETE RESTRICT,
                FechaUtc INTEGER NOT NULL CHECK(FechaUtc>0),
                Tipo TEXT NOT NULL CHECK(Tipo IN ('Confirmacion','Inconformidad')),
                Descripcion TEXT,
                CHECK ((Tipo='Confirmacion' AND Descripcion IS NULL) OR
                       (Tipo='Inconformidad' AND COALESCE(length(trim(Descripcion)),0) BETWEEN 1 AND 500)),
                PRIMARY KEY(JornadaId,SolicitudId),
                FOREIGN KEY(JornadaId,SolicitudId) REFERENCES ResultadosParada(JornadaId,SolicitudId) ON DELETE RESTRICT
            )
            """);
        c.Execute("""
            CREATE TABLE ResolucionesParada (
                JornadaId INTEGER NOT NULL, SolicitudId INTEGER NOT NULL,
                GestorId INTEGER NOT NULL REFERENCES Usuarios(Id) ON DELETE RESTRICT,
                FechaUtc INTEGER NOT NULL CHECK(FechaUtc>0),
                Tipo TEXT NOT NULL CHECK(Tipo IN ('Reprogramar','Cerrar')),
                Justificacion TEXT NOT NULL CHECK(length(trim(Justificacion)) BETWEEN 1 AND 500),
                PRIMARY KEY(JornadaId,SolicitudId),
                FOREIGN KEY(JornadaId,SolicitudId) REFERENCES ResultadosParada(JornadaId,SolicitudId) ON DELETE RESTRICT
            )
            """);
        c.Execute("CREATE INDEX IX_ResultadosParada_Solicitud ON ResultadosParada(SolicitudId,JornadaId DESC)");
        foreach (var tabla in new[] { "RespuestasCiudadanas", "ResolucionesParada" })
        foreach (var evento in new[] { "UPDATE", "DELETE" })
            CrearProteccion(c, tabla, evento, "1");

        c.Execute("""
            CREATE VIEW SeguimientoIntentos AS
            SELECT r.*, d.Tipo AS Respuesta, d.FechaUtc AS FechaRespuestaUtc, d.Descripcion AS DescripcionCiudadana,
                   z.Tipo AS Resolucion, z.FechaUtc AS FechaResolucionUtc, z.Justificacion, z.GestorId,
                   CASE WHEN d.Tipo='Confirmacion' THEN 'Completada'
                        WHEN z.Tipo='Cerrar' THEN 'Cerrada sin recogida confirmada'
                        WHEN z.Tipo='Reprogramar' THEN 'Pendiente de reprogramación'
                        WHEN d.Tipo='Inconformidad' THEN 'En revisión'
                        WHEN r.Tipo='Incidencia' THEN 'Incidencia'
                        WHEN s.UsuarioId IS NULL THEN 'En revisión'
                        ELSE 'Recogida pendiente de confirmación' END AS Estado
            FROM ResultadosParada r JOIN Solicitudes s ON s.Id=r.SolicitudId
            LEFT JOIN RespuestasCiudadanas d ON d.JornadaId=r.JornadaId AND d.SolicitudId=r.SolicitudId
            LEFT JOIN ResolucionesParada z ON z.JornadaId=r.JornadaId AND z.SolicitudId=r.SolicitudId
            """);
        c.Execute("""
            CREATE VIEW CasosRecogida AS
            SELECT i.*,
                   CASE WHEN i.Respuesta='Inconformidad' THEN 'Inconformidad'
                        WHEN i.Tipo='Incidencia' THEN 'Incidencia' ELSE 'Recogida sin propietario' END AS TipoCaso
            FROM SeguimientoIntentos i JOIN Solicitudes s ON s.Id=i.SolicitudId
            WHERE i.Tipo='Incidencia' OR i.Respuesta='Inconformidad'
                OR (s.UsuarioId IS NULL AND i.Tipo='Recogida' AND i.Respuesta IS NULL)
            """);
        c.Execute("""
            CREATE TRIGGER ValidarRespuestaCiudadana BEFORE INSERT ON RespuestasCiudadanas
            WHEN NOT EXISTS (
                SELECT 1 FROM SeguimientoIntentos i JOIN JornadaSolicitudes p
                  ON p.JornadaId=i.JornadaId AND p.SolicitudId=i.SolicitudId AND p.Activa=1
                JOIN Solicitudes s ON s.Id=i.SolicitudId JOIN Usuarios u ON u.Id=s.UsuarioId
                WHERE i.JornadaId=NEW.JornadaId AND i.SolicitudId=NEW.SolicitudId AND NEW.FechaUtc>=i.FechaUtc
                  AND i.Tipo='Recogida' AND i.Respuesta IS NULL AND i.Resolucion IS NULL
                  AND u.Id=NEW.CiudadanoId AND u.Rol='Ciudadano' AND u.Activo=1)
            BEGIN SELECT RAISE(ABORT,'La respuesta ciudadana no corresponde al intento vigente.'); END
            """);
        c.Execute("""
            CREATE TRIGGER ValidarResolucionParada BEFORE INSERT ON ResolucionesParada
            WHEN NOT EXISTS (
                SELECT 1 FROM CasosRecogida i JOIN JornadaSolicitudes p
                  ON p.JornadaId=i.JornadaId AND p.SolicitudId=i.SolicitudId AND p.Activa=1
                JOIN EjecucionJornadas e ON e.JornadaId=i.JornadaId
                JOIN Usuarios u ON u.Id=NEW.GestorId AND u.Rol='Gestor' AND u.Activo=1
                WHERE i.JornadaId=NEW.JornadaId AND i.SolicitudId=NEW.SolicitudId AND i.Resolucion IS NULL
                  AND NEW.FechaUtc>=COALESCE(i.FechaRespuestaUtc,i.FechaUtc)
                  AND (NEW.Tipo='Cerrar' OR (e.FinUtc IS NOT NULL AND i.TipoCaso<>'Recogida sin propietario')))
            BEGIN SELECT RAISE(ABORT,'La resolución no corresponde a un caso vigente.'); END
            """);
        AdaptarProteccionV11(c);
        c.Execute("""
            CREATE TRIGGER LiberarReservaReprogramacion AFTER INSERT ON ResolucionesParada
            WHEN NEW.Tipo='Reprogramar'
            BEGIN
                UPDATE JornadaSolicitudes SET Activa=0 WHERE JornadaId=NEW.JornadaId AND SolicitudId=NEW.SolicitudId AND Activa=1;
            END
            """);
        c.Execute("""
            CREATE TRIGGER ValidarNuevoIntento BEFORE INSERT ON JornadaSolicitudes
            WHEN COALESCE((
                SELECT i.Resolucion IS NOT 'Reprogramar' OR NEW.JornadaId<=i.JornadaId
                FROM SeguimientoIntentos i WHERE i.SolicitudId=NEW.SolicitudId ORDER BY i.JornadaId DESC LIMIT 1
            ),0)
            BEGIN SELECT RAISE(ABORT,'La solicitud no tiene autorización para un nuevo intento.'); END
            """);
        c.Execute("PRAGMA user_version = 11");
    }

    private static void AdaptarProteccionV11(SQLiteConnection c)
    {
        c.Execute("DROP TRIGGER ProtegerAsignacionJornada");
        CrearProteccionAsignacion(c, LiberacionAutorizada);
        c.Execute("DROP TRIGGER ProtegerEjecucion_JornadaSolicitudes_UPDATE");
        CrearProteccion(c, "JornadaSolicitudes", "UPDATE", $"""
            EXISTS (SELECT 1 FROM EjecucionJornadas WHERE JornadaId IN (OLD.JornadaId,NEW.JornadaId))
            AND NOT ({LiberacionAutorizada})
            """);
        ProtegerDatosSolicitudes(c, conservarHistoricos: true);
    }

    internal static void CrearProteccionAsignacion(SQLiteConnection c, string excepcion = "0") =>
        c.Execute($"""
            CREATE TRIGGER ProtegerAsignacionJornada BEFORE UPDATE OF JornadaId,SolicitudId,Activa ON JornadaSolicitudes
            WHEN NEW.JornadaId<>OLD.JornadaId OR NEW.SolicitudId<>OLD.SolicitudId
              OR (NEW.Activa<>OLD.Activa AND NOT ({excepcion}) AND
                  (NEW.Activa<>0 OR NOT EXISTS (SELECT 1 FROM Jornadas WHERE Id=OLD.JornadaId AND Estado='Cancelada')))
            BEGIN SELECT RAISE(ABORT,'La asignación de la jornada no se puede modificar.'); END
            """);
}
