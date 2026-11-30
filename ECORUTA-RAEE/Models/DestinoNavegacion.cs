namespace ECORUTA_RAEE.Models;

internal static class DestinoNavegacion
{
    internal static string Coordenadas(PuntoRecogida punto) =>
        FormattableString.Invariant($"{punto.Latitud:R},{punto.Longitud:R}");

    internal static Uri GoogleMaps(PuntoRecogida punto) =>
        new("https://www.google.com/maps/dir/?api=1&travelmode=driving&destination=" +
            Uri.EscapeDataString(Coordenadas(punto)));
}
