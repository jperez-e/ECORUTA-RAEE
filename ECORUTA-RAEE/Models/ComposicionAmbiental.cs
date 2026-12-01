namespace ECORUTA_RAEE.Models;

internal sealed record PorcionAmbiental(string Categoria, double Valor, double Proporcion);

internal sealed record ComposicionAmbiental(double Total, IReadOnlyList<PorcionAmbiental> Porciones)
{
    internal static ComposicionAmbiental Crear(IEnumerable<CategoriaAmbiental> categorias, bool porPeso)
    {
        var valores = categorias.Select(c => (c.Categoria, Valor: porPeso ? c.Peso : c.Unidades))
            .Select(c => (c.Categoria, Valor: double.IsFinite(c.Valor) && c.Valor > 0 ? c.Valor : 0))
            .GroupBy(c => c.Categoria, StringComparer.OrdinalIgnoreCase)
            .Select(g => (Categoria: g.Key, Valor: g.Sum(c => c.Valor)))
            .OrderByDescending(c => c.Valor).ThenBy(c => c.Categoria, StringComparer.CurrentCultureIgnoreCase).ToArray();
        double total = valores.Sum(c => c.Valor);
        return new(total, valores.Select(c => new PorcionAmbiental(c.Categoria, c.Valor, total > 0 ? c.Valor / total : 0)).ToArray());
    }
}
