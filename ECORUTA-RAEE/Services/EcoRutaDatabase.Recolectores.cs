using SQLite;

namespace ECORUTA_RAEE.Services;

internal sealed partial class EcoRutaDatabase
{
    private static void CrearEsquemaRecolectores(SQLiteConnection c)
    {
        c.Execute("""
            CREATE TABLE HistorialRecolectoresJornada (
                JornadaId INTEGER NOT NULL REFERENCES Jornadas(Id) ON DELETE RESTRICT,
                Revision INTEGER NOT NULL CHECK (Revision > 0),
                AnteriorId INTEGER REFERENCES Usuarios(Id) ON DELETE RESTRICT,
                RecolectorId INTEGER NOT NULL REFERENCES Usuarios(Id) ON DELETE RESTRICT,
                GestorId INTEGER NOT NULL REFERENCES Usuarios(Id) ON DELETE RESTRICT,
                FechaUtc INTEGER NOT NULL CHECK (FechaUtc > 0),
                Motivo TEXT,
                PRIMARY KEY (JornadaId, Revision),
                CHECK ((Revision = 1 AND AnteriorId IS NULL AND Motivo IS NULL)
                    OR (Revision > 1 AND AnteriorId IS NOT NULL AND AnteriorId <> RecolectorId
                        AND Motivo IS NOT NULL AND length(trim(Motivo)) BETWEEN 1 AND 300))
            )
            """);
        c.Execute("CREATE INDEX IX_HistorialRecolectores_Responsable ON HistorialRecolectoresJornada(RecolectorId, JornadaId)");
        c.Execute("""
            CREATE VIEW RecolectorJornadaVigente AS
            SELECT h.* FROM HistorialRecolectoresJornada h
            WHERE h.Revision = (SELECT MAX(x.Revision) FROM HistorialRecolectoresJornada x WHERE x.JornadaId = h.JornadaId)
            """);
        c.Execute("""
            CREATE TRIGGER ValidarRecolectorJornada BEFORE INSERT ON HistorialRecolectoresJornada
            WHEN NOT EXISTS (SELECT 1 FROM Jornadas WHERE Id = NEW.JornadaId AND Estado = 'Programada')
              OR NOT EXISTS (SELECT 1 FROM Usuarios WHERE Id = NEW.RecolectorId AND Rol = 'Recolector' AND Activo = 1)
              OR NOT EXISTS (SELECT 1 FROM Usuarios WHERE Id = NEW.GestorId AND Rol = 'Gestor' AND Activo = 1)
              OR NEW.Revision <> 1 + COALESCE((SELECT Revision FROM RecolectorJornadaVigente WHERE JornadaId = NEW.JornadaId), 0)
              OR NEW.AnteriorId IS NOT (SELECT RecolectorId FROM RecolectorJornadaVigente WHERE JornadaId = NEW.JornadaId)
            BEGIN
                SELECT RAISE(ABORT, 'Asignación de recolector incompatible.');
            END
            """);
        c.Execute("""
            CREATE TRIGGER ProtegerHistorialRecolectoresEdicion BEFORE UPDATE ON HistorialRecolectoresJornada
            BEGIN SELECT RAISE(ABORT, 'El historial de responsables no se edita.'); END
            """);
        c.Execute("""
            CREATE TRIGGER ProtegerHistorialRecolectoresEliminacion BEFORE DELETE ON HistorialRecolectoresJornada
            BEGIN SELECT RAISE(ABORT, 'El historial de responsables no se elimina.'); END
            """);
        c.Execute("""
            CREATE TRIGGER ProtegerCuentaRecolectorAsignado BEFORE UPDATE OF Activo, Rol ON Usuarios
            WHEN (NEW.Activo <> 1 OR NEW.Rol <> 'Recolector') AND EXISTS (
                SELECT 1 FROM RecolectorJornadaVigente a JOIN Jornadas j ON j.Id = a.JornadaId
                WHERE a.RecolectorId = OLD.Id AND j.Estado = 'Programada')
            BEGIN SELECT RAISE(ABORT, 'El recolector tiene jornadas programadas.'); END
            """);
        c.Execute("PRAGMA user_version = 9");
    }
}
