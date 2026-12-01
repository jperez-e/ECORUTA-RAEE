using System.Globalization;
using System.Text;
using ECORUTA_RAEE.Models;

namespace ECORUTA_RAEE.Services;

internal sealed class CatalogoTerritorial
{
    private const string IdDistritoNacional = "dn-01";
    private static readonly StringComparer OrdenNombres =
        StringComparer.Create(CultureInfo.GetCultureInfo("es-DO"), ignoreCase: true);
    private readonly Dictionary<string, DivisionTerritorial> _porId;
    private readonly Dictionary<string, IReadOnlyList<DivisionTerritorial>> _hijas;
    private readonly IReadOnlyList<DivisionTerritorial> _provincias;
    private readonly (DivisionTerritorial Division, string Nombre)[] _indiceBusqueda;

    internal FuenteTerritorial Fuente { get; }
    internal DivisionTerritorial DistritoNacional => _porId[IdDistritoNacional];

    internal CatalogoTerritorial(DatosCatalogoTerritorial datos)
    {
        if (datos.VersionFormato != 1 || datos.Fuente is not { } fuente ||
            fuente.FechaCorte == default || fuente.FechaExtraccion < fuente.FechaCorte ||
            string.IsNullOrWhiteSpace(fuente.Institucion) || string.IsNullOrWhiteSpace(fuente.Edicion) ||
            !Uri.IsWellFormedUriString(fuente.PublicacionUrl, UriKind.Absolute) ||
            datos.Divisiones is not { Length: > 0 })
            throw new InvalidDataException("El formato o la fuente del catálogo territorial no son válidos.");

        Fuente = fuente;
        _porId = new(StringComparer.Ordinal);
        var codigos = new HashSet<string>(StringComparer.Ordinal);
        foreach (var division in datos.Divisiones)
        {
            if (division is null || string.IsNullOrWhiteSpace(division.Nombre) ||
                division.CodigoOne is not { Length: 6 } codigo || !codigo.All(char.IsAsciiDigit))
                throw new InvalidDataException("Hay una división territorial sin nombre o código válido.");

            var (id, padre) = IdentidadPorCodigo(division.Tipo, codigo);
            if (division.Id != id || division.PadreId != padre ||
                !_porId.TryAdd(id, division) || !codigos.Add(codigo))
                throw new InvalidDataException($"Identificador, código o padre inválido en {codigo}.");
        }

        foreach (var division in _porId.Values)
        {
            if (division.PadreId is { } padreId && (!_porId.TryGetValue(padreId, out var padre) ||
                (division.Tipo == TipoDivisionTerritorial.Municipio
                    ? !EsProvinciaODistrito(padre)
                    : padre.Tipo != TipoDivisionTerritorial.Municipio)))
                throw new InvalidDataException($"El padre de {division.Id} no existe o tiene un tipo incorrecto.");
        }

        var ordenadas = _porId.Values.OrderBy(d => d.Nombre, OrdenNombres)
            .ThenBy(d => d.Id, StringComparer.Ordinal).ToArray();
        _provincias = Array.AsReadOnly(ordenadas.Where(EsProvinciaODistrito).ToArray());
        _hijas = ordenadas.Where(d => d.PadreId is not null).GroupBy(d => d.PadreId!, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<DivisionTerritorial>)Array.AsReadOnly(g.ToArray()), StringComparer.Ordinal);
        _indiceBusqueda = ordenadas.Select(d => (d, NormalizarNombre(d.Nombre))).ToArray();
        if (_indiceBusqueda.GroupBy(e => (e.Division.PadreId, e.Division.Tipo, e.Nombre)).Any(g => g.Count() > 1))
            throw new InvalidDataException("Hay nombres duplicados en el mismo nivel y territorio padre.");

        if (!_porId.ContainsKey(IdDistritoNacional) ||
            ObtenerMunicipios(IdDistritoNacional) is not [{ Id: "m-0101" }] ||
            ObtenerDistritosMunicipales("m-0101").Count != 0)
            throw new InvalidDataException("La jerarquía del Distrito Nacional no corresponde al catálogo.");
    }

    internal IReadOnlyList<DivisionTerritorial> ObtenerProvincias() => _provincias;

    internal IReadOnlyList<DivisionTerritorial> ObtenerMunicipios(string provinciaId) =>
        ObtenerPorId(provinciaId) is { } provincia && EsProvinciaODistrito(provincia)
            ? ObtenerHijas(provinciaId) : [];

    internal IReadOnlyList<DivisionTerritorial> ObtenerDistritosMunicipales(string municipioId) =>
        ObtenerPorId(municipioId)?.Tipo == TipoDivisionTerritorial.Municipio ? ObtenerHijas(municipioId) : [];

    internal DivisionTerritorial? ObtenerPorId(string? id) => id is null ? null : _porId.GetValueOrDefault(id);

    internal bool EsHijaDe(string divisionId, string padreId) =>
        ObtenerPorId(divisionId)?.PadreId == padreId && _porId.ContainsKey(padreId);

    internal bool EsSeleccionValida(string provinciaId, string municipioId, string? distritoMunicipalId = null) =>
        ObtenerPorId(municipioId)?.Tipo == TipoDivisionTerritorial.Municipio && EsHijaDe(municipioId, provinciaId) &&
        (distritoMunicipalId is null ||
            (ObtenerPorId(distritoMunicipalId)?.Tipo == TipoDivisionTerritorial.DistritoMunicipal &&
             EsHijaDe(distritoMunicipalId, municipioId)));

    internal IReadOnlyList<DivisionTerritorial> ObtenerJerarquia(string id)
    {
        var ruta = new List<DivisionTerritorial>(3);
        for (var actual = ObtenerPorId(id); actual is not null; actual = ObtenerPorId(actual.PadreId))
            ruta.Add(actual);
        ruta.Reverse();
        return ruta.AsReadOnly();
    }

    internal IReadOnlyList<DivisionTerritorial> Buscar(string? nombre, string? bajoId = null, TipoDivisionTerritorial? tipo = null)
    {
        string termino = NormalizarNombre(nombre ?? "");
        if (termino.Length == 0 || (bajoId is not null && !_porId.ContainsKey(bajoId)))
            return [];

        return Array.AsReadOnly(_indiceBusqueda
            .Where(e => (tipo is null || e.Division.Tipo == tipo) &&
                e.Nombre.Contains(termino, StringComparison.Ordinal) &&
                (bajoId is null || EsDescendienteDe(e.Division, bajoId)))
            .Select(e => e.Division).ToArray());
    }

    private IReadOnlyList<DivisionTerritorial> ObtenerHijas(string padreId) => _hijas.GetValueOrDefault(padreId) ?? [];

    private bool EsDescendienteDe(DivisionTerritorial division, string ancestroId)
    {
        for (var padreId = division.PadreId; padreId is not null; padreId = _porId[padreId].PadreId)
            if (padreId == ancestroId)
                return true;
        return false;
    }

    private static bool EsProvinciaODistrito(DivisionTerritorial division) =>
        division.Tipo is TipoDivisionTerritorial.Provincia or TipoDivisionTerritorial.DistritoNacional;

    private static string IdProvincia(string codigo) => codigo.StartsWith("01", StringComparison.Ordinal)
        ? IdDistritoNacional : $"p-{codigo[..2]}";

    private static (string Id, string? PadreId) IdentidadPorCodigo(TipoDivisionTerritorial tipo, string codigo)
    {
        string provinciaId = IdProvincia(codigo);
        string municipioId = $"m-{codigo[..4]}";
        return tipo switch
        {
            TipoDivisionTerritorial.DistritoNacional when codigo == "010000" => (IdDistritoNacional, null),
            TipoDivisionTerritorial.Provincia when provinciaId != IdDistritoNacional && codigo[2..] == "0000" =>
                (provinciaId, null),
            TipoDivisionTerritorial.Municipio when codigo[2..4] != "00" && codigo[4..] == "00" =>
                (municipioId, provinciaId),
            TipoDivisionTerritorial.DistritoMunicipal when codigo[2..4] != "00" && codigo[4..] is not ("00" or "01") =>
                ($"dm-{codigo}", municipioId),
            _ => throw new InvalidDataException($"El código {codigo} no corresponde a su nivel territorial.")
        };
    }

    internal static string NormalizarNombre(string texto)
    {
        var nombre = new StringBuilder(texto.Length);
        foreach (var letra in texto.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(letra) != UnicodeCategory.NonSpacingMark)
                nombre.Append(char.ToUpperInvariant(letra));
        return string.Join(' ', nombre.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
