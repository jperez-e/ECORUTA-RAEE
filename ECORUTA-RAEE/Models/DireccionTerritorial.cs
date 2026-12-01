using ECORUTA_RAEE.Services;

namespace ECORUTA_RAEE.Models;

internal readonly record struct DireccionTerritorial(string? MunicipioId, string? DistritoId, string? Sector)
{
    internal const int LongitudMaximaSector = 100;
    internal bool Vacia => MunicipioId is null && DistritoId is null && Sector is null;

    internal bool EsValida(CatalogoTerritorial catalogo) =>
        catalogo.ObtenerPorId(MunicipioId)?.PadreId is { } provincia &&
        catalogo.EsSeleccionValida(provincia, MunicipioId!, DistritoId) &&
        Sector?.Trim().Length is > 0 and <= LongitudMaximaSector;

    internal string Formatear(CatalogoTerritorial? catalogo)
    {
        var jerarquia = catalogo?.ObtenerJerarquia(DistritoId ?? MunicipioId ?? "");
        var partes = jerarquia?.Reverse().Select(d => d.NombreVisible) ?? [];
        return string.Join(", ", new[] { Sector }.Concat(partes).Where(s => !string.IsNullOrWhiteSpace(s)));
    }

    internal void AplicarA(SolicitudRecoleccion solicitud)
    {
        solicitud.MunicipioTerritorialId = MunicipioId;
        solicitud.DistritoMunicipalId = DistritoId;
        solicitud.SectorLocalidad = Sector?.Trim();
    }
}
