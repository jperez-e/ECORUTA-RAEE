namespace ECORUTA_RAEE.Models;

internal sealed record SeleccionUbicacion(PuntoRecogida? Punto, string Zona, string? Sector)
{
    internal static bool HayDiscrepancia(string? elegida, string? sugerida) =>
        !string.IsNullOrWhiteSpace(elegida) && !string.IsNullOrWhiteSpace(sugerida) &&
        !string.Equals(elegida, sugerida, StringComparison.OrdinalIgnoreCase);

    internal static SeleccionUbicacion? Crear(PuntoRecogida? punto, string? zona, string? sector)
    {
        if (zona is null || !ElegibilidadRecogida.Zonas.Contains(zona))
            return null;

        sector = zona == "Otra zona" ? sector?.Trim() : null;
        return zona == "Otra zona" && (string.IsNullOrEmpty(sector) || sector.Length > 100)
            ? null : new(punto, zona, sector);
    }
}
