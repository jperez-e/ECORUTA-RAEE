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
        "ResiduoFormPage", "ResiduosSolicitudPage", "JornadaDetallePage"
    };

    internal static bool Permite(RolUsuario perfil, string ruta)
    {
        var segmentos = Uri.UnescapeDataString(ruta.Split('?', '#')[0])
            .Split('/', StringSplitOptions.RemoveEmptyEntries);
        return segmentos.All(segmento =>
            (perfil == RolUsuario.Ciudadano || !EsModulo(segmento, "mis-solicitudes")) &&
            (perfil == RolUsuario.Recolector || !EsModulo(segmento, "jornadas-campo")) &&
            (perfil == RolUsuario.Gestor || !Administrativas.Contains(segmento)) &&
            (perfil != RolUsuario.Recolector ||
                !segmento.Equals("SolicitudFormPage", StringComparison.OrdinalIgnoreCase)));
    }

    private static bool EsModulo(string segmento, string modulo) =>
        segmento.Equals(modulo, StringComparison.OrdinalIgnoreCase) ||
        segmento.Equals(modulo + "-contenido", StringComparison.OrdinalIgnoreCase);
}
