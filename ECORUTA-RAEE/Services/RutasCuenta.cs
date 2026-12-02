using ECORUTA_RAEE.Models;
namespace ECORUTA_RAEE.Services;

internal static class RutasCuenta
{
    internal const string SolicitudesGestion = "//principal/solicitudes/solicitudes-contenido";
    internal const string SolicitudesCiudadano = "//principal/mis-solicitudes/mis-solicitudes-contenido";
    internal const string JornadasCampo = "//principal/jornadas-campo/jornadas-campo-contenido";

    private static readonly HashSet<string> Administrativas = new(StringComparer.OrdinalIgnoreCase)
    {
        "solicitudes", "SolicitudesPage", "residuos", "ResiduosPage",
        "jornadas", "JornadasPage", "estadisticas", "EstadisticasPage", "recolectores", "RecolectoresPage",
        "ResiduoFormPage", "ResiduosSolicitudPage", "JornadaDetallePage", "casos-recogida", "CasosRecogidaPage"
    };

    internal static bool Permite(RolUsuario perfil, string ruta)
    {
        var segmentos = Uri.UnescapeDataString(ruta.Split('?', '#')[0])
            .Split('/', StringSplitOptions.RemoveEmptyEntries);
        return segmentos.Select(NormalizarSegmento).All(segmento =>
            (perfil == RolUsuario.Ciudadano || !segmento.Equals("mis-solicitudes", StringComparison.OrdinalIgnoreCase)) &&
            (perfil == RolUsuario.Recolector || !segmento.Equals("jornadas-campo", StringComparison.OrdinalIgnoreCase)) &&
            (perfil == RolUsuario.Gestor || !Administrativas.Contains(segmento)) &&
            (perfil != RolUsuario.Recolector ||
                !segmento.Equals("SolicitudFormPage", StringComparison.OrdinalIgnoreCase)));
    }

    private static string NormalizarSegmento(string segmento)
    {
        const string contenido = "-contenido";
        const string modulo = "-modulo";
        if (segmento.EndsWith(contenido, StringComparison.OrdinalIgnoreCase))
            segmento = segmento[..^contenido.Length];
        return segmento.EndsWith(modulo, StringComparison.OrdinalIgnoreCase) ? segmento[..^modulo.Length] : segmento;
    }
}
