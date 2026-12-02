using ECORUTA_RAEE.Models;
using SQLite;

namespace ECORUTA_RAEE.Services;

internal sealed partial class JornadaService
{
    internal async Task<VistaPreviaJornada?> ObtenerVistaMunicipalAsync(string municipioId)
    {
        Autenticacion.Instancia.Exigir(RolUsuario.Gestor);
        var db = await EcoRutaDatabase.Instance.GetConnectionAsync();
        if (ResolverMunicipio(municipioId) is not { } territorio)
            return null;
        VistaPreviaJornada? resultado = null;
        await db.RunInTransactionAsync(c =>
        {
            var solicitudes = LeerCandidatasMunicipio(c, municipioId);
            resultado = new(ResumirMunicipio(territorio, solicitudes, LeerUmbrales(c)), solicitudes)
            {
                Unidades = LeerUnidadesCandidatas(c, "s.MunicipioTerritorialId = ?", municipioId)
            };
        });
        return resultado;
    }

    internal async Task<JornadaRecoleccion?> CrearMunicipalAsync(string municipioId, DateTime fecha,
        IReadOnlyCollection<int> idsConfirmados, int recolectorId = 0, int jornadasConfirmadas = 0,
        ResumenProgramacion? resumenConfirmado = null)
    {
        var gestor = Autenticacion.Instancia.Exigir(RolUsuario.Gestor);
        var ids = idsConfirmados.ToHashSet();
        if (fecha.Date < DateTime.Today || ids.Count == 0 || ids.Count != idsConfirmados.Count)
            return null;
        var db = await EcoRutaDatabase.Instance.GetConnectionAsync();
        if (ResolverMunicipio(municipioId) is not { } territorio)
            return null;

        JornadaRecoleccion? resultado = null;
        await db.RunInTransactionAsync(c =>
        {
            var seleccion = LeerCandidatasMunicipio(c, municipioId).Where(s => ids.Contains(s.Id)).ToList();
            var umbrales = LeerUmbrales(c);
            if (fecha.Date < DateTime.Today || seleccion.Count != ids.Count ||
                !PuedeAsignar(c, gestor.Id, recolectorId, fecha, jornadasConfirmadas) ||
                !ResumirMunicipio(territorio, seleccion, umbrales).AlcanzaUmbral ||
                !CoincideProgramacion(c, resumenConfirmado, seleccion, umbrales))
                return;

            var jornada = new JornadaRecoleccion
            {
                Zona = territorio.Nombre, MunicipioTerritorialId = municipioId,
                FechaCreacion = DateTime.Now, FechaProgramada = fecha.Date, Solicitudes = seleccion
            };
            InsertarConSolicitudes(c, jornada);
            GuardarResponsable(c, jornada.Id, gestor.Id, recolectorId);
            resultado = jornada;
        });
        return resultado;
    }

    private static List<SolicitudRecoleccion> LeerCandidatasMunicipio(SQLiteConnection c, string municipioId) =>
        c.Query<SolicitudRecoleccion>($"""
            SELECT s.* FROM Solicitudes s
            WHERE s.MunicipioTerritorialId = ? AND {FiltroDisponible} {OrdenDisponibilidad}
            """, municipioId).Where(ElegibilidadRecogida.EsTerritorial).ToList();

    private static void InsertarConSolicitudes(SQLiteConnection c, JornadaRecoleccion jornada)
    {
        c.Insert(jornada);
        foreach (var solicitud in jornada.Solicitudes)
            c.Execute("INSERT INTO JornadaSolicitudes (JornadaId, SolicitudId) VALUES (?, ?)", jornada.Id, solicitud.Id);
    }

    internal const string PuntoValidoSql = """
        COALESCE(s.Latitud BETWEEN -90 AND 90 AND s.Longitud BETWEEN -180 AND 180, 0)
        """;

    internal static IReadOnlyList<ZonaDisponible> LeerGruposElegibles(SQLiteConnection c,
        AmbitoTerritorial territorio, UmbralesJornada umbrales)
    {
        var argumentos = new List<object>();
        string condicion = territorio.Condicion("s", argumentos);
        return c.Query<TotalesSolicitudesZona>($"""
            SELECT s.MunicipioTerritorialId AS MunicipioId,
                   CASE WHEN s.MunicipioTerritorialId IS NULL THEN trim(s.Zona) ELSE '' END AS Zona,
                   COUNT(*) AS Cantidad, SUM(s.PesoTotalEstimado) AS Peso
            FROM Solicitudes s
            WHERE {condicion} AND {FiltroDisponible}
                AND ecoruta_elegible(s.Zona, s.Estado, s.Latitud, s.Longitud,
                    s.MunicipioTerritorialId, s.DistritoMunicipalId, s.SectorLocalidad)
            GROUP BY s.MunicipioTerritorialId,
                (CASE WHEN s.MunicipioTerritorialId IS NULL THEN trim(s.Zona) ELSE '' END) COLLATE NOCASE
            """, argumentos.ToArray())
            .Select(g => g.MunicipioId is { } id && ResolverMunicipio(id) is { } m
                ? new ZonaDisponible(m.Nombre, g.Cantidad, g.Peso, umbrales, id, m.ProvinciaId)
                : new ZonaDisponible(g.Zona, g.Cantidad, g.Peso, umbrales))
            .OrderByDescending(z => z.AlcanzaUmbral)
            .ThenBy(z => z.Zona)
            .ToArray();
    }

    private static (string MunicipioId, string ProvinciaId, string Nombre)? ResolverMunicipio(string municipioId)
    {
        var catalogo = ServicioTerritorial.Instancia.CatalogoCargado;
        if (catalogo?.ObtenerPorId(municipioId) is not { Tipo: TipoDivisionTerritorial.Municipio, PadreId: { } provinciaId } municipio ||
            catalogo.ObtenerPorId(provinciaId) is not { } provincia)
            return null;
        return (municipio.Id, provincia.Id, $"{municipio.Nombre}, {provincia.Nombre}");
    }

    private static ZonaDisponible ResumirMunicipio((string MunicipioId, string ProvinciaId, string Nombre) territorio,
        IEnumerable<SolicitudRecoleccion> solicitudes, UmbralesJornada umbrales) =>
        new(territorio.Nombre, solicitudes.Count(), solicitudes.Sum(s => s.PesoTotalEstimado),
            umbrales, territorio.MunicipioId, territorio.ProvinciaId);
}
