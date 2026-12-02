using ECORUTA_RAEE.Models;

internal static class PruebasAccionesCampo
{
    internal static void Ejecutar()
    {
        var solicitud = new SolicitudRecoleccion
        {
            Latitud = 18.501234567, Longitud = -70.009876543, CodigoSolicitud = "SOL-0008",
            NombreContacto = "  Lucía & Ana  ", TelefonoContacto = "(829) 555-0100"
        };
        var punto = DestinoNavegacion.PuntoDe(solicitud)!;
        Verificar(DestinoNavegacion.IntentGoogleMaps(punto) == "google.navigation:q=18.501234567,-70.009876543&mode=d",
            "El intent debe pedir navegación con las coordenadas exactas.");
        Verificar(DestinoNavegacion.GoogleMaps(punto).AbsoluteUri ==
            "https://www.google.com/maps/dir/?api=1&travelmode=driving&dir_action=navigate&destination=18.501234567%2C-70.009876543",
            "La alternativa web debe pedir indicaciones al mismo punto, sin datos de contacto.");
        solicitud.Latitud = 91;
        Verificar(DestinoNavegacion.PuntoDe(solicitud) is null, "Una coordenada fuera de rango debe impedir la apertura.");
        solicitud.Latitud = null;
        Verificar(DestinoNavegacion.PuntoDe(solicitud) is null, "Un punto incompleto debe impedir la apertura.");

        var enlace = ContactoWhatsApp.Preparar(solicitud);
        Verificar(enlace is { Scheme: "https", Host: "wa.me", AbsolutePath: "/18295550100" } &&
            enlace.Query.Contains("%26", StringComparison.Ordinal) &&
            Uri.UnescapeDataString(enlace.Query) ==
                "?text=¡Hola, Lucía & Ana! Soy del equipo de recogida de EcoRuta RAEE. Te contacto para coordinar la recogida de los equipos electrónicos de la solicitud SOL-0008. ¿Puedes confirmarme tu disponibilidad? Gracias.",
            "El número local y el mensaje personalizado deben llegar codificados como un solo parámetro.");

        solicitud.TelefonoContacto = "+34 600 000 000";
        solicitud.NombreContacto = null;
        Verificar(ContactoWhatsApp.Preparar(solicitud) is { AbsolutePath: "/34600000000" } internacional &&
            Uri.UnescapeDataString(internacional.Query).StartsWith("?text=¡Hola!", StringComparison.Ordinal),
            "Un teléfono internacional debe funcionar con saludo genérico si falta el nombre.");
        foreach (var invalido in new[] { null, "", "2125550100", "+1 809 555 ABCD" })
        {
            solicitud.TelefonoContacto = invalido;
            Verificar(ContactoWhatsApp.Preparar(solicitud) is null, "Un teléfono ausente o inválido no debe generar un destino.");
        }
        Console.WriteLine("APROBADO: destinos exactos de Maps y mensajes preparados de WhatsApp.");
    }

    private static void Verificar(bool condicion, string mensaje)
    {
        if (!condicion)
            throw new InvalidOperationException(mensaje);
    }
}
