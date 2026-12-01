using ECORUTA_RAEE.Models;

namespace ECORUTA_RAEE.Services;

internal readonly record struct AmbitoTerritorial(string? Provincia = null, string? Municipio = null,
    string? Distrito = null, bool Historicas = false)
{
    internal string Condicion(string alias, List<object> argumentos)
    {
        if (Historicas)
            return Provincia is null && Municipio is null && Distrito is null
                ? $"{alias}.MunicipioTerritorialId IS NULL" : "0";
        var catalogo = ServicioTerritorial.Instancia.CatalogoCargado;
        if (Municipio is { } municipio)
        {
            if (Provincia is null || catalogo?.EsSeleccionValida(Provincia, municipio, Distrito) != true)
                return "0";
            argumentos.Add(municipio);
            if (Distrito is null)
                return $"{alias}.MunicipioTerritorialId = ?";
            argumentos.Add(Distrito);
            return $"{alias}.MunicipioTerritorialId = ? AND {alias}.DistritoMunicipalId = ?";
        }
        if (Distrito is not null)
            return "0";
        if (Provincia is null)
            return "1";
        var municipios = catalogo?.ObtenerMunicipios(Provincia);
        if (municipios is not { Count: > 0 })
            return "0";
        argumentos.AddRange(municipios.Select(m => (object)m.Id));
        return $"{alias}.MunicipioTerritorialId IN ({string.Join(",", municipios.Select(_ => "?"))})";
    }
}
