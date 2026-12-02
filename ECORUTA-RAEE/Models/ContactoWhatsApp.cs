namespace ECORUTA_RAEE.Models;

internal static class ContactoWhatsApp
{
    internal static string? NormalizarTelefono(SolicitudRecoleccion solicitud)
    {
        var telefono = solicitud.TelefonoContacto;
        if (!DatosContacto.TryNormalizarTelefono(telefono, false, out var numero) &&
            !DatosContacto.TryNormalizarTelefono(telefono, true, out numero))
            return null;
        return numero;
    }

    internal static Uri? Preparar(SolicitudRecoleccion solicitud)
    {
        if (NormalizarTelefono(solicitud) is not { } numero)
            return null;

        var nombre = DatosContacto.NormalizarNombre(solicitud.NombreContacto);
        string saludo = nombre is null ? "¡Hola!" : $"¡Hola, {nombre}!";
        string mensaje = $"{saludo} Soy del equipo de recogida de EcoRuta RAEE. " +
            $"Te contacto para coordinar la recogida de los equipos electrónicos de la solicitud {solicitud.CodigoSolicitud}. " +
            "¿Puedes confirmarme tu disponibilidad? Gracias.";
        return new Uri($"https://wa.me/{numero[1..]}?text={Uri.EscapeDataString(mensaje)}");
    }
}
