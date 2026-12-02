using ECORUTA_RAEE.Models;
using SQLite;

namespace ECORUTA_RAEE.Services;

internal static class SeguimientoRecogidaService
{
    internal static bool ActorVigente(SQLiteConnection c, IdentidadUsuario actor) =>
        Autenticacion.Instancia.Actual is { } actual && actual.Id == actor.Id && actual.Rol == actor.Rol
        && c.ExecuteScalar<int>("SELECT EXISTS(SELECT 1 FROM Usuarios WHERE Id=? AND Rol=? AND Activo=1)",
            actor.Id, actor.Rol.ToString()) == 1;

    internal static Task<bool> ResponderAsync(int jornada, int solicitud, bool confirmar, string? descripcion = null)
    {
        var actor = Autenticacion.Instancia.Exigir(RolUsuario.Ciudadano);
        var nota = descripcion?.Trim();
        if (!confirmar && (nota is null || nota.Length is 0 or > 500))
            return Task.FromResult(false);
        return EjecutarAsync(actor, c => c.Execute("""
            INSERT INTO RespuestasCiudadanas(JornadaId,SolicitudId,CiudadanoId,FechaUtc,Tipo,Descripcion)
            SELECT i.JornadaId,i.SolicitudId,?,MAX(i.FechaUtc,?),?,?
            FROM SeguimientoIntentos i JOIN Solicitudes s ON s.Id=i.SolicitudId
            JOIN JornadaSolicitudes p ON p.JornadaId=i.JornadaId AND p.SolicitudId=i.SolicitudId
            WHERE i.JornadaId=? AND i.SolicitudId=? AND p.Activa=1 AND s.UsuarioId=?
              AND i.Tipo='Recogida' AND i.Respuesta IS NULL AND i.Resolucion IS NULL
            """, actor.Id, DateTime.UtcNow.Ticks, confirmar ? "Confirmacion" : "Inconformidad",
            confirmar ? null! : nota!, jornada, solicitud, actor.Id) == 1);
    }

    internal static Task<bool> ResolverAsync(int jornada, int solicitud, bool reprogramar, string? justificacion)
    {
        var actor = Autenticacion.Instancia.Exigir(RolUsuario.Gestor);
        string? nota = justificacion?.Trim();
        if (nota is null || nota.Length is 0 or > 500)
            return Task.FromResult(false);
        return EjecutarAsync(actor, c => c.Execute("""
            INSERT INTO ResolucionesParada(JornadaId,SolicitudId,GestorId,FechaUtc,Tipo,Justificacion)
            SELECT i.JornadaId,i.SolicitudId,?,MAX(COALESCE(i.FechaRespuestaUtc,i.FechaUtc),?),?,?
            FROM CasosRecogida i JOIN JornadaSolicitudes p ON p.JornadaId=i.JornadaId AND p.SolicitudId=i.SolicitudId
            JOIN EjecucionJornadas e ON e.JornadaId=i.JornadaId
            WHERE i.JornadaId=? AND i.SolicitudId=? AND p.Activa=1 AND i.Resolucion IS NULL
              AND (?=0 OR (e.FinUtc IS NOT NULL AND i.TipoCaso<>'Recogida sin propietario'))
            """, actor.Id, DateTime.UtcNow.Ticks, reprogramar ? "Reprogramar" : "Cerrar", nota, jornada, solicitud,
            reprogramar ? 1 : 0) == 1);
    }

    internal static async Task<(PaginaSolicitudes<CasoRecogida> Pagina, int Pendientes)> ObtenerCasosAsync(
        int pagina, string? codigo, string? tipo, bool? resuelto)
    {
        var actor = Autenticacion.Instancia.Exigir(RolUsuario.Gestor);
        var db = await EcoRutaDatabase.Instance.GetConnectionAsync();
        PaginaSolicitudes<CasoRecogida> resultado = PaginaSolicitudes<CasoRecogida>.Preparar(0, 1);
        int pendientes = 0;
        await db.RunInTransactionAsync(c =>
        {
            if (!ActorVigente(c, actor))
                throw new UnauthorizedAccessException();
            const string origen = """
                FROM CasosRecogida i JOIN Solicitudes s ON s.Id=i.SolicitudId
                JOIN JornadasOperativas j ON j.Id=i.JornadaId
                JOIN Usuarios r ON r.Id=i.RecolectorId LEFT JOIN Usuarios g ON g.Id=i.GestorId
                WHERE instr(upper(s.CodigoSolicitud),upper(?))>0
                  AND (? IS NULL OR i.TipoCaso=?) AND (? IS NULL OR (i.Resolucion IS NOT NULL)=?)
                """;
            int? cerrado = resuelto.HasValue ? (resuelto.Value ? 1 : 0) : null;
            object[] filtros = [codigo?.Trim() ?? "", tipo!, tipo!, cerrado!, cerrado!];
            pendientes = c.ExecuteScalar<int>("SELECT COUNT(*) FROM CasosRecogida WHERE Resolucion IS NULL");
            resultado = PaginaSolicitudes<CasoRecogida>.Preparar(c.ExecuteScalar<int>($"SELECT COUNT(*) {origen}", filtros), pagina);
            if (resultado.Total != 0)
                resultado = resultado with
                {
                    Registros = c.Query<CasoRecogida>($"""
                        SELECT i.*,s.CodigoSolicitud AS Codigo,j.Zona,j.FechaProgramada,j.Estado AS EstadoJornada,
                               r.Nombre AS Recolector,g.Nombre AS Gestor
                        {origen} ORDER BY i.Resolucion IS NOT NULL, COALESCE(i.FechaRespuestaUtc,i.FechaUtc) DESC,
                            i.JornadaId DESC,i.SolicitudId DESC LIMIT ? OFFSET ?
                        """, [.. filtros, resultado.Tamano, resultado.Desplazamiento])
                };
        });
        return (resultado, pendientes);
    }

    internal static IReadOnlyList<IntentoRecogida> LeerIntentos(SQLiteConnection c, int solicitud) =>
        c.Query<IntentoRecogida>("""
            SELECT p.JornadaId,p.SolicitudId,j.FechaProgramada,j.Estado AS EstadoJornada,j.InicioUtc,j.FinUtc,u.Nombre AS Recolector,
                   i.Tipo,i.FechaUtc,i.Motivo,i.Observaciones,i.Respuesta,i.FechaRespuestaUtc,i.DescripcionCiudadana,
                   i.Resolucion,i.FechaResolucionUtc,i.Justificacion
            FROM JornadaSolicitudes p JOIN JornadasOperativas j ON j.Id=p.JornadaId
            LEFT JOIN SeguimientoIntentos i ON i.JornadaId=p.JornadaId AND i.SolicitudId=p.SolicitudId
            LEFT JOIN RecolectorJornadaVigente a ON a.JornadaId=p.JornadaId
            LEFT JOIN Usuarios u ON u.Id=COALESCE(i.RecolectorId,a.RecolectorId)
            WHERE p.SolicitudId=? ORDER BY p.JornadaId DESC
            """, solicitud);

    private static async Task<bool> EjecutarAsync(IdentidadUsuario actor, Func<SQLiteConnection, bool> escribir)
    {
        var db = await EcoRutaDatabase.Instance.GetConnectionAsync();
        bool aplicado = false;
        await db.RunInTransactionAsync(c =>
        {
            if (!ActorVigente(c, actor))
                throw new UnauthorizedAccessException();
            aplicado = escribir(c);
        });
        return aplicado;
    }
}
