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
            resultado = new(ResumirMunicipio(territorio, solicitudes, LeerUmbrales(c)), solicitudes);
        });
        return resultado;
    }

    internal async Task<JornadaRecoleccion?> CrearMunicipalAsync(string municipioId, DateTime fecha,
        IReadOnlyCollection<int> idsConfirmados)
    {
        Autenticacion.Instancia.Exigir(RolUsuario.Gestor);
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
            if (fecha.Date < DateTime.Today || seleccion.Count != ids.Count ||
                !ResumirMunicipio(territorio, seleccion, LeerUmbrales(c)).AlcanzaUmbral)
                return;

            var jornada = new JornadaRecoleccion
            {
                Zona = territorio.Nombre, MunicipioTerritorialId = municipioId,
                FechaCreacion = DateTime.Now, FechaProgramada = fecha.Date, Solicitudes = seleccion
            };
            InsertarConSolicitudes(c, jornada);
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

    private static IEnumerable<ZonaDisponible> AgruparMunicipios(IEnumerable<SolicitudRecoleccion> pendientes,
        UmbralesJornada umbrales) =>
        pendientes.Where(s => s.TerritorioConfirmado && ElegibilidadRecogida.EsTerritorial(s))
            .GroupBy(s => s.MunicipioTerritorialId!, StringComparer.Ordinal)
            .Select(grupo => ResumirMunicipio(ResolverMunicipio(grupo.Key)!.Value, grupo, umbrales));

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
