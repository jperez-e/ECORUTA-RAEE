using System.Globalization;

namespace ECORUTA_RAEE.Models;

internal static class PresentacionTexto
{
    private static readonly TextInfo Espanol = CultureInfo.GetCultureInfo("es-DO").TextInfo;

    internal static string Cantidad(long valor, string singular, string plural) =>
        $"{valor} {(valor == 1 ? singular : plural)}";

    internal static string NombreTerritorial(string nombre)
    {
        if (nombre != nombre.ToUpperInvariant())
            return nombre;

        // Las entradas de la ONE vienen en mayúsculas. Los códigos y los nombres originales se conservan.
        return string.Join(", ", nombre.Split(", ", StringSplitOptions.None).Select(parte =>
            string.Join(' ', parte.ToLowerInvariant().Split(' ').Select((palabra, indice) =>
                indice > 0 && palabra is "de" or "del" or "el" or "la" or "las" or "los" or "en" or "y" or "e"
                    ? palabra : Espanol.ToTitleCase(palabra)))));
    }
}
