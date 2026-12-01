namespace ECORUTA_RAEE.Models;

internal enum TipoDivisionTerritorial
{
    Provincia = 1,
    DistritoNacional,
    Municipio,
    DistritoMunicipal
}

internal sealed record DivisionTerritorial(
    string Id, string CodigoOne, string Nombre, TipoDivisionTerritorial Tipo, string? PadreId)
{
    internal string NombreVisible => PresentacionTexto.NombreTerritorial(Nombre);
}

internal sealed record FuenteTerritorial(
    string Institucion, string Edicion, DateOnly FechaCorte, DateOnly FechaExtraccion,
    string PublicacionUrl, string LicenciaPublicacionUrl, IReadOnlyList<string> CapasAtributosUrls, string Nota);

internal sealed record DatosCatalogoTerritorial(
    int VersionFormato, FuenteTerritorial Fuente, DivisionTerritorial[] Divisiones);
