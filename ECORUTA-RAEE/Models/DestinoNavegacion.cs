namespace ECORUTA_RAEE.Models;

internal static class DestinoNavegacion
{
    internal static PuntoRecogida? PuntoDe(SolicitudRecoleccion solicitud) =>
        solicitud.Latitud is double latitud && solicitud.Longitud is double longitud
            ? PuntoRecogida.Crear(latitud, longitud) : null;

    internal static string Coordenadas(PuntoRecogida punto) =>
        FormattableString.Invariant($"{punto.Latitud:R},{punto.Longitud:R}");

    internal static string IntentGoogleMaps(PuntoRecogida punto) =>
        $"google.navigation:q={Coordenadas(punto)}&mode=d";

    internal static Uri GoogleMaps(PuntoRecogida punto) =>
        new("https://www.google.com/maps/dir/?api=1&travelmode=driving&dir_action=navigate&destination=" +
            Uri.EscapeDataString(Coordenadas(punto)));
}
