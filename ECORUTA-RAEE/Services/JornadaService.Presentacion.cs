using ECORUTA_RAEE.Models;
using SQLite;

namespace ECORUTA_RAEE.Services;

internal sealed partial class JornadaService
{
    private static IReadOnlyDictionary<int, long> LeerUnidadesCandidatas(SQLiteConnection c, string condicion, string territorio) =>
        c.Query<UnidadesSolicitud>($"""
            SELECT r.SolicitudId, SUM(r.Cantidad) AS Unidades
            FROM Residuos r JOIN Solicitudes s ON s.Id = r.SolicitudId
            WHERE {condicion} AND {FiltroDisponible}
                AND ecoruta_elegible(s.Zona, s.Estado, s.Latitud, s.Longitud,
                    s.MunicipioTerritorialId, s.DistritoMunicipalId, s.SectorLocalidad)
            GROUP BY r.SolicitudId
            """, territorio).ToDictionary(f => f.SolicitudId, f => f.Unidades);

    // Consulta conjunta de las paradas, incluidos los vínculos históricos para las jornadas canceladas.
    private static IReadOnlyDictionary<int, ResumenJornadaCampo> LeerResumenesGestion(SQLiteConnection c)
    {
        var jornadas = c.Query<JornadaCampoFila>("""
            SELECT j.Id, j.Zona, j.MunicipioTerritorialId, j.FechaProgramada, j.HuellaRuta, j.MetodoRuta,
                   a.RecolectorId, u.Nombre AS Recolector, j.Estado,j.InicioUtc,j.FinUtc FROM JornadasOperativas j
            LEFT JOIN RecolectorJornadaVigente a ON a.JornadaId = j.Id LEFT JOIN Usuarios u ON u.Id = a.RecolectorId
            """);
        var paradas = c.Query<ParadaCampoFila>($"""
            SELECT js.JornadaId, js.OrdenRuta, {ColumnasParadaCampo}, COALESCE(e.Unidades, 0) AS Unidades
            FROM JornadaSolicitudes js JOIN Solicitudes s ON s.Id = js.SolicitudId
            LEFT JOIN (SELECT r.SolicitudId, SUM(r.Cantidad) AS Unidades FROM Residuos r
                WHERE EXISTS (SELECT 1 FROM JornadaSolicitudes a WHERE a.SolicitudId = r.SolicitudId)
                GROUP BY r.SolicitudId) e ON e.SolicitudId = s.Id
            ORDER BY s.FechaRegistro, s.Id
            """).ToLookup(f => f.JornadaId);
        return jornadas.ToDictionary(j => j.Id, j => PrepararCampo(j, paradas[j.Id].ToArray()).Resumen);
    }

    private sealed class UnidadesSolicitud
    {
        public int SolicitudId { get; set; }
        public long Unidades { get; set; }
    }
}
