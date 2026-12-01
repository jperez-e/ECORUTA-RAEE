using System.Text.Json;
using ECORUTA_RAEE.Models;

namespace ECORUTA_RAEE.Services;

internal sealed record ContextoTerritorialMapa(CatalogoTerritorial Catalogo, DivisionTerritorial Provincia,
    DivisionTerritorial? Municipio, DivisionTerritorial? Distrito)
{
    internal DivisionTerritorial Division => Distrito ?? Municipio ?? Provincia;
    internal string Nombre => string.Join(", ", Catalogo.ObtenerJerarquia(Division.Id).Reverse().Select(d => d.Nombre));
}

internal sealed record TerritorioGeocodificado(DivisionTerritorial Provincia, DivisionTerritorial Municipio,
    DivisionTerritorial? Distrito)
{
    internal string Nombre => string.Join(", ", new[] { Distrito?.Nombre, Municipio.Nombre, Provincia.Nombre }.OfType<string>());

    internal bool Coincide(ContextoTerritorialMapa contexto) =>
        Provincia == contexto.Provincia && Municipio == contexto.Municipio && Distrito == contexto.Distrito;

    internal bool IndicaCambio(ContextoTerritorialMapa? contexto) =>
        contexto is not null && (Provincia != contexto.Provincia ||
            (contexto.Municipio is not null && Municipio != contexto.Municipio) ||
            (contexto.Distrito is not null && Distrito is not null && Distrito != contexto.Distrito));

    internal bool PermiteAplicar(ContextoTerritorialMapa? contexto) =>
        contexto is null || (!Coincide(contexto) &&
            !(Municipio == contexto.Municipio && contexto.Distrito is not null && Distrito is null));
}

internal sealed record EncuadreTerritorial(PuntoRecogida Centro, int Zoom, double[]? Limites)
{
    internal string Preferencia => Limites is { } b
        ? FormattableString.Invariant($"rect:{b[0]:R},{b[1]:R},{b[2]:R},{b[3]:R}")
        : FormattableString.Invariant($"proximity:{Centro.Longitud:R},{Centro.Latitud:R}");
}

internal static class ResolverTerritorioMapa
{
    private static bool Dominicana(JsonElement lugar) =>
        lugar.ValueKind == JsonValueKind.Object && Texto(lugar, "country_code")?.Equals("do", StringComparison.OrdinalIgnoreCase) == true;

    internal static TerritorioGeocodificado? Resolver(JsonElement resultados, CatalogoTerritorial catalogo)
    {
        var coincidencias = new List<TerritorioGeocodificado>();
        foreach (var lugar in resultados.EnumerateArray())
        {
            if (!Dominicana(lugar) || Texto(lugar, "result_type") is not ("building" or "amenity" or "street" or "suburb" or "district" or "city" or "county"))
                continue;
            if (ResolverLugar(lugar, catalogo) is not { } territorio)
                return null;
            coincidencias.Add(territorio);
        }
        if (coincidencias.Count == 0 || coincidencias.Select(c => c.Municipio).Distinct().Count() != 1 ||
            coincidencias.Select(c => c.Distrito).OfType<DivisionTerritorial>().Distinct().Count() > 1)
            return null;
        return coincidencias.FirstOrDefault(c => c.Distrito is not null) ?? coincidencias[0];
    }

    private static TerritorioGeocodificado? ResolverLugar(JsonElement lugar, CatalogoTerritorial catalogo)
    {
        var provincia = Provincia(lugar, catalogo);
        if (provincia is null)
            return null;

        var municipios = catalogo.ObtenerMunicipios(provincia.Id);
        string? tipo = Texto(lugar, "result_type");
        string? municipioDeclarado = Texto(lugar, "municipality");
        var nombresMunicipales = new[] { Texto(lugar, "county"), municipioDeclarado, Texto(lugar, "city"),
            tipo is "city" or "county" ? Texto(lugar, "name") : null };
        var candidatos = municipios.Where(m => nombresMunicipales.Any(n => Coincide(m, n))).ToArray();
        if (candidatos.Length != 1 || (!string.IsNullOrWhiteSpace(municipioDeclarado) && !Coincide(candidatos[0], municipioDeclarado)))
            return null;
        var municipio = candidatos[0];
        // Un distrito o barrio puede compartir nombre con un distrito municipal. Exigimos el municipio padre.
        var nombreDistrito = Texto(lugar, "district");
        var nombresDistritales = new[] { nombreDistrito, Texto(lugar, "suburb"),
            tipo is "district" ? Texto(lugar, "name") : null };
        var distritos = catalogo.ObtenerDistritosMunicipales(municipio.Id)
            .Where(d => nombresDistritales.Any(n => Coincide(d, n))).ToArray();
        if (distritos.Length > 1 || nombresDistritales.Where(DeclaraDistritoMunicipal)
            .Any(n => !distritos.Any(d => Coincide(d, n))) || (distritos.Length == 0 && tipo == "district"))
            return null;
        return new(provincia, municipio, distritos.SingleOrDefault());
    }

    internal static int Afinidad(JsonElement lugar, ContextoTerritorialMapa? contexto)
    {
        if (contexto is null || Provincia(lugar, contexto.Catalogo) != contexto.Provincia)
            return 0;
        var resuelto = ResolverLugar(lugar, contexto.Catalogo);
        if (resuelto is null || resuelto.Municipio != contexto.Municipio)
            return 1;
        return contexto.Distrito is not null && resuelto.Distrito == contexto.Distrito ? 3 : 2;
    }

    internal static EncuadreTerritorial? Encuadre(JsonElement candidatos, ContextoTerritorialMapa contexto)
    {
        var encontrados = new List<EncuadreTerritorial>();
        foreach (var feature in candidatos.EnumerateArray())
        {
            if (feature.ValueKind != JsonValueKind.Object || !feature.TryGetProperty("properties", out var lugar) ||
                !Dominicana(lugar) || Provincia(lugar, contexto.Catalogo) != contexto.Provincia)
                continue;
            string? tipo = Texto(lugar, "result_type");
            bool corresponde = contexto.Division.Tipo switch
            {
                TipoDivisionTerritorial.Provincia or TipoDivisionTerritorial.DistritoNacional => tipo == "state",
                TipoDivisionTerritorial.Municipio => tipo is "city" or "county" &&
                    ResolverLugar(lugar, contexto.Catalogo)?.Municipio == contexto.Municipio,
                _ => tipo == "district" && ResolverLugar(lugar, contexto.Catalogo)?.Distrito == contexto.Distrito
            };
            if (!corresponde || !Coincide(contexto.Division, Texto(lugar, "name") ??
                Texto(lugar, tipo == "state" ? "state" : tipo!)) ||
                !lugar.TryGetProperty("lat", out var lat) || lat.ValueKind != JsonValueKind.Number ||
                !lugar.TryGetProperty("lon", out var lon) || lon.ValueKind != JsonValueKind.Number ||
                !lat.TryGetDouble(out double latitud) || !lon.TryGetDouble(out double longitud) ||
                PuntoRecogida.Crear(latitud, longitud) is not { } centro)
                continue;
            double[]? limites = null;
            if (feature.TryGetProperty("bbox", out var bbox) && bbox.ValueKind == JsonValueKind.Array &&
                bbox.GetArrayLength() == 4 && bbox.EnumerateArray().All(n => n.ValueKind == JsonValueKind.Number))
            {
                var b = bbox.EnumerateArray().Select(n => n.GetDouble()).ToArray();
                if (b[0] < b[2] && b[1] < b[3] && b[0] <= longitud && longitud <= b[2] &&
                    b[1] <= latitud && latitud <= b[3] && PuntoRecogida.Crear(b[1], b[0]) is not null &&
                    PuntoRecogida.Crear(b[3], b[2]) is not null)
                    limites = b;
            }
            int zoom = contexto.Distrito is not null ? 13 : contexto.Municipio is not null ? 12 : 9;
            encontrados.Add(new(centro, zoom, limites));
        }
        return encontrados.Count == 1 ? encontrados[0] : null;
    }

    private static DivisionTerritorial? Provincia(JsonElement lugar, CatalogoTerritorial catalogo)
    {
        string? estado = Texto(lugar, "state");
        return catalogo.ObtenerProvincias().SingleOrDefault(p => Coincide(p, estado));
    }

    private static bool DeclaraDistritoMunicipal(string? nombre) => nombre is not null &&
        CatalogoTerritorial.NormalizarNombre(nombre).StartsWith("DISTRITO MUNICIPAL ", StringComparison.Ordinal);

    private static bool Coincide(DivisionTerritorial division, string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
            return false;
        string nombre = CatalogoTerritorial.NormalizarNombre(texto);
        string oficial = CatalogoTerritorial.NormalizarNombre(division.Nombre);
        // ONE 2021, Distrito Nacional y Santiago: la cabecera urbana puede aparecer como ciudad en la respuesta.
        if ((division.Id, nombre) is ("m-0101", "SANTO DOMINGO") or ("m-2501", "SANTIAGO DE LOS CABALLEROS"))
            return true;
        string? prefijo = division.Tipo switch
        {
            TipoDivisionTerritorial.Provincia => "PROVINCIA",
            TipoDivisionTerritorial.Municipio => "MUNICIPIO",
            TipoDivisionTerritorial.DistritoMunicipal => "DISTRITO MUNICIPAL",
            _ => null
        };
        return nombre == oficial || (prefijo is not null &&
            (nombre == $"{prefijo} {oficial}" || nombre == $"{prefijo} DE {oficial}"));
    }

    private static string? Texto(JsonElement lugar, string propiedad) =>
        lugar.TryGetProperty(propiedad, out var valor) && valor.ValueKind == JsonValueKind.String
            ? valor.GetString() : null;
}
