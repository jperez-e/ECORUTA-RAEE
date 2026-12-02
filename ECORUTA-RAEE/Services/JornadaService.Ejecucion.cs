using ECORUTA_RAEE.Models;
using SQLite;

namespace ECORUTA_RAEE.Services;

internal sealed partial class JornadaService
{
    internal static IReadOnlyList<string> MotivosIncidencia { get; } = [
        "Ciudadano ausente", "Ubicación incorrecta o inaccesible", "Equipos no disponibles",
        "Ciudadano solicita reprogramación", "Problema de acceso", "Otro motivo"];

    internal Task<bool> IniciarAsync(int id) => EjecutarCampoAsync(id, JornadaRecoleccion.Programada, (c, actor) =>
        c.Execute("""
            INSERT INTO EjecucionJornadas(JornadaId,InicioUtc,IniciadaPor)
            SELECT ?,?,? WHERE EXISTS (SELECT 1 FROM JornadaSolicitudes WHERE JornadaId=? AND Activa=1)
            AND NOT EXISTS (SELECT 1 FROM EjecucionJornadas WHERE IniciadaPor=? AND FinUtc IS NULL)
            """, id, DateTime.UtcNow.Ticks, actor.Id, id, actor.Id) == 1);

    internal Task<bool> RegistrarResultadoAsync(int id, int solicitudId, string? motivo = null, string? observaciones = null)
    {
        var nota = observaciones?.Trim();
        if (motivo is null ? !string.IsNullOrEmpty(nota) :
            !MotivosIncidencia.Contains(motivo) || nota?.Length > 500 ||
            (motivo == "Otro motivo" && string.IsNullOrWhiteSpace(nota)))
            return Task.FromResult(false);
        return EjecutarCampoAsync(id, JornadaRecoleccion.EnCurso, (c, actor) => c.Execute("""
            INSERT INTO ResultadosParada(JornadaId,SolicitudId,Tipo,FechaUtc,RecolectorId,Motivo,Observaciones)
            SELECT e.JornadaId,?,?,MAX(e.InicioUtc,?),?,?,? FROM EjecucionJornadas e
            WHERE e.JornadaId=? AND EXISTS(SELECT 1 FROM JornadaSolicitudes p WHERE p.JornadaId=e.JornadaId AND p.SolicitudId=? AND p.Activa=1)
              AND NOT EXISTS(SELECT 1 FROM ResultadosParada r WHERE r.JornadaId=e.JornadaId AND r.SolicitudId=?)
            """, solicitudId, motivo is null ? "Recogida" : "Incidencia", DateTime.UtcNow.Ticks,
            actor.Id, motivo!, string.IsNullOrEmpty(nota) ? null! : nota, id, solicitudId, solicitudId) == 1);
    }

    internal Task<bool> FinalizarAsync(int id) => EjecutarCampoAsync(id, JornadaRecoleccion.EnCurso, (c, actor) =>
        c.Execute("""
            UPDATE EjecucionJornadas SET FinUtc=MAX(?,InicioUtc,COALESCE(
                (SELECT MAX(FechaUtc) FROM ResultadosParada WHERE JornadaId=?),InicioUtc)),FinalizadaPor=?
            WHERE JornadaId=? AND NOT EXISTS (
                SELECT 1 FROM JornadaSolicitudes p LEFT JOIN ResultadosParada r
                  ON r.JornadaId=p.JornadaId AND r.SolicitudId=p.SolicitudId
                WHERE p.JornadaId=? AND p.Activa=1 AND r.SolicitudId IS NULL)
            """, DateTime.UtcNow.Ticks, id, actor.Id, id, id) == 1);

    private static async Task<bool> EjecutarCampoAsync(int id, string estado, Func<SQLiteConnection, IdentidadUsuario, bool> operacion)
    {
        var actor = Autenticacion.Instancia.Exigir(RolUsuario.Recolector);
        var db = await EcoRutaDatabase.Instance.GetConnectionAsync();
        bool aplicado = false;
        await db.RunInTransactionAsync(c =>
        {
            if (PuedeConsultarCampo(c, actor) && c.ExecuteScalar<int>("""
                SELECT EXISTS(SELECT 1 FROM JornadasOperativas j JOIN RecolectorJornadaVigente a ON a.JornadaId=j.Id
                WHERE j.Id=? AND j.Estado=? AND a.RecolectorId=?)
                """, id, estado, actor.Id) == 1)
                aplicado = operacion(c, actor);
        });
        return aplicado;
    }

    private static IReadOnlyDictionary<int, ResultadoParada> LeerResultados(SQLiteConnection c, int id) =>
        c.Query<ResultadoParada>("""
            SELECT SolicitudId,Tipo,FechaUtc,RecolectorId,Motivo,Observaciones,Respuesta,Resolucion,Estado AS EstadoSeguimiento
            FROM SeguimientoIntentos WHERE JornadaId=?
            """, id)
            .ToDictionary(r => r.SolicitudId);

    private static ProgresoJornada LeerProgreso(SQLiteConnection c, int id) =>
        c.Query<ProgresoJornada>("""
            SELECT j.InicioUtc,j.FinUtc,
                (SELECT COUNT(*) FROM ResultadosParada r WHERE r.JornadaId=j.Id AND r.Tipo='Recogida') AS Recogidas,
                (SELECT COUNT(*) FROM ResultadosParada r WHERE r.JornadaId=j.Id AND r.Tipo='Incidencia') AS Incidencias
            FROM JornadasOperativas j WHERE j.Id=?
            """, id).Single();
}
