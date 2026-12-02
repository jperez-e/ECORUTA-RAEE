using ECORUTA_RAEE.Models;
using SQLite;

namespace ECORUTA_RAEE.Services;

internal sealed partial class JornadaService
{
    internal async Task<IReadOnlyList<RecolectorDisponible>> RecolectoresDisponiblesAsync(DateTime fecha)
    {
        Autenticacion.Instancia.Exigir(RolUsuario.Gestor);
        var db = await EcoRutaDatabase.Instance.GetConnectionAsync();
        Autenticacion.Instancia.Exigir(RolUsuario.Gestor);
        return await db.QueryAsync<RecolectorDisponible>("""
            SELECT u.Id, u.Nombre, COUNT(j.Id) AS Jornadas FROM Usuarios u
            LEFT JOIN RecolectorJornadaVigente a ON a.RecolectorId = u.Id
            LEFT JOIN JornadasOperativas j ON j.Id = a.JornadaId AND j.Estado IN ('Programada','En curso') AND j.FechaProgramada = ?
            WHERE u.Rol = 'Recolector' AND u.Activo = 1
            GROUP BY u.Id, u.Nombre ORDER BY u.Nombre COLLATE NOCASE, u.Id
            """, fecha.Date);
    }

    internal async Task<IReadOnlyList<HistorialRecolector>> HistorialRecolectoresAsync(int jornadaId)
    {
        Autenticacion.Instancia.Exigir(RolUsuario.Gestor);
        var db = await EcoRutaDatabase.Instance.GetConnectionAsync();
        Autenticacion.Instancia.Exigir(RolUsuario.Gestor);
        return await db.QueryAsync<HistorialRecolector>("""
            SELECT a.Revision, a.RecolectorId, u.Nombre AS Recolector, p.Nombre AS Anterior,
                   g.Nombre AS Gestor, a.FechaUtc, a.Motivo
            FROM HistorialRecolectoresJornada a JOIN Usuarios u ON u.Id = a.RecolectorId
            JOIN Usuarios g ON g.Id = a.GestorId LEFT JOIN Usuarios p ON p.Id = a.AnteriorId
            WHERE a.JornadaId = ? ORDER BY a.Revision DESC
            """, jornadaId);
    }

    internal async Task<bool> AsignarRecolectorAsync(int jornadaId, int recolectorId, int revisionEsperada,
        int jornadasConfirmadas, string? motivo)
    {
        var gestor = Autenticacion.Instancia.Exigir(RolUsuario.Gestor);
        var db = await EcoRutaDatabase.Instance.GetConnectionAsync();
        bool guardado = false;
        await db.RunInTransactionAsync(c =>
        {
            var jornada = c.Query<JornadaRecoleccion>("SELECT * FROM JornadasOperativas WHERE Id=?", jornadaId).SingleOrDefault();
            var anterior = LeerResponsable(c, jornadaId);
            var razon = motivo?.Trim();
            if (jornada?.Estado != JornadaRecoleccion.Programada ||
                (anterior?.Revision ?? 0) != revisionEsperada || anterior?.RecolectorId == recolectorId ||
                (anterior is not null && (razon is null || razon.Length is < 1 or > 300)) ||
                !PuedeAsignar(c, gestor.Id, recolectorId, jornada.FechaProgramada, jornadasConfirmadas))
                return;
            GuardarResponsable(c, jornada.Id, gestor.Id, recolectorId, anterior, razon);
            guardado = true;
        });
        return guardado;
    }

    private static bool PuedeAsignar(SQLiteConnection c, int gestorId, int recolectorId, DateTime fecha, int jornadasConfirmadas) =>
        Autenticacion.Instancia.Exigir(RolUsuario.Gestor).Id == gestorId &&
        CuentaActiva(c, gestorId, RolUsuario.Gestor) && CuentaActiva(c, recolectorId, RolUsuario.Recolector) &&
        c.ExecuteScalar<int>("""
            SELECT COUNT(*) FROM RecolectorJornadaVigente a JOIN JornadasOperativas j ON j.Id = a.JornadaId
            WHERE a.RecolectorId = ? AND j.Estado IN ('Programada','En curso') AND j.FechaProgramada = ?
            """, recolectorId, fecha.Date) == jornadasConfirmadas;

    private static bool CuentaActiva(SQLiteConnection c, int id, RolUsuario rol) =>
        c.ExecuteScalar<int>("SELECT EXISTS(SELECT 1 FROM Usuarios WHERE Id = ? AND Rol = ? AND Activo = 1)", id, rol.ToString()) == 1;

    private static bool CoincideProgramacion(SQLiteConnection c, ResumenProgramacion? confirmada,
        IReadOnlyCollection<SolicitudRecoleccion> solicitudes, UmbralesJornada umbrales)
    {
        if (confirmada is null)
            return true;
        if (umbrales != confirmada.Umbrales || solicitudes.Sum(s => s.PesoTotalEstimado) != confirmada.Peso)
            return false;
        long unidades = solicitudes.Select(s => s.Id).Chunk(400).Sum(ids =>
            c.ExecuteScalar<long>($"SELECT COALESCE(SUM(Cantidad),0) FROM Residuos WHERE SolicitudId IN ({string.Join(",", ids.Select(_ => "?"))})",
                ids.Cast<object>().ToArray()));
        return unidades == confirmada.Unidades;
    }

    private static bool PuedeConsultarCampo(SQLiteConnection c, IdentidadUsuario actor) =>
        Autenticacion.Instancia.Actual is { } vigente && vigente.Id == actor.Id && vigente.Rol == actor.Rol &&
        CuentaActiva(c, actor.Id, actor.Rol);

    internal async Task<bool> PuedeVerMapaCampoAsync(int jornadaId, int? paradaInicial)
    {
        var actor = Autenticacion.Instancia.Exigir(RolUsuario.Recolector, RolUsuario.Gestor);
        var db = await EcoRutaDatabase.Instance.GetConnectionAsync();
        bool autorizado = false;
        await db.RunInTransactionAsync(c => autorizado = PuedeVerMapaCampo(c, actor, jornadaId, paradaInicial));
        return autorizado;
    }

    private static bool PuedeVerMapaCampo(SQLiteConnection c, IdentidadUsuario actor, int jornadaId, int? paradaInicial) =>
        PuedeConsultarCampo(c, actor) && c.ExecuteScalar<int>("""
            SELECT EXISTS(SELECT 1 FROM JornadasOperativas j LEFT JOIN RecolectorJornadaVigente a ON a.JornadaId = j.Id
            WHERE j.Id = ? AND j.Estado IN ('Programada','En curso') AND (? = 1 OR a.RecolectorId = ?)
              AND (? IS NULL OR EXISTS (SELECT 1 FROM JornadaSolicitudes js
                   WHERE js.JornadaId = j.Id AND js.SolicitudId = ? AND js.Activa = 1)))
            """, jornadaId, actor.Rol == RolUsuario.Gestor, actor.Id, paradaInicial!, paradaInicial!) == 1;

    private static HistorialRecolector? LeerResponsable(SQLiteConnection c, int jornadaId) =>
        c.Query<HistorialRecolector>("""
            SELECT a.Revision, a.RecolectorId, u.Nombre AS Recolector
            FROM RecolectorJornadaVigente a JOIN Usuarios u ON u.Id = a.RecolectorId WHERE a.JornadaId = ?
            """, jornadaId).SingleOrDefault();

    private static void GuardarResponsable(SQLiteConnection c, int jornadaId, int gestorId, int recolectorId,
        HistorialRecolector? anterior = null, string? motivo = null) =>
        c.Execute("""
            INSERT INTO HistorialRecolectoresJornada(JornadaId, Revision, AnteriorId, RecolectorId, GestorId, FechaUtc, Motivo)
            VALUES (?, ?, ?, ?, ?, ?, ?)
            """, jornadaId, (anterior?.Revision ?? 0) + 1, anterior?.RecolectorId!, recolectorId, gestorId,
            DateTime.UtcNow.Ticks, anterior is null ? null! : motivo!);

    internal static IReadOnlyList<JornadaAsignada> LeerJornadasAsignadas(SQLiteConnection c, int recolectorId) =>
        c.Query<JornadaAsignada>("""
            SELECT j.Id, j.Zona, j.FechaProgramada FROM JornadasOperativas j
            JOIN RecolectorJornadaVigente a ON a.JornadaId = j.Id
            WHERE a.RecolectorId = ? AND j.Estado IN ('Programada','En curso') ORDER BY j.FechaProgramada, j.Id
            """, recolectorId);
}
