using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;

internal static class PruebasTerritorio
{
    internal static async Task EjecutarAsync()
    {
        var catalogo = await ServicioTerritorial.Instancia.CargarAsync();
        var provincias = catalogo.ObtenerProvincias();
        var municipios = provincias.SelectMany(p => catalogo.ObtenerMunicipios(p.Id)).ToArray();
        var distritos = municipios.SelectMany(m => catalogo.ObtenerDistritosMunicipales(m.Id)).ToArray();
        var divisiones = provincias.Concat(municipios).Concat(distritos).ToArray();

        Verificar(catalogo.Fuente.Edicion == "División Territorial 2021" &&
            catalogo.Fuente.FechaCorte == new DateOnly(2021, 6, 30) &&
            provincias.Count(p => p.Tipo == TipoDivisionTerritorial.Provincia) == 31 && provincias.Count == 32 &&
            municipios.Length == 158 && distritos.Length == 235,
            "Los conteos deben coincidir con la edición ONE 2021.");
        Verificar(divisiones.Length == 425 && divisiones.Select(d => d.Id).Distinct().Count() == 425 &&
            divisiones.Select(d => d.CodigoOne).Distinct().Count() == 425 &&
            divisiones.All(d => catalogo.ObtenerPorId(d.Id) == d && d.CodigoOne.Length == 6 &&
                d.CodigoOne.All(char.IsAsciiDigit)) &&
            divisiones.GroupBy(d => (d.PadreId, d.Tipo, d.Nombre)).All(g => g.Count() == 1),
            "Cada fila debe tener un identificador y un código de texto únicos.");
        Verificar(municipios.All(m => m.PadreId is { } p && catalogo.EsSeleccionValida(p, m.Id)) &&
            distritos.All(d => catalogo.ObtenerJerarquia(d.Id) is [var p, var m, var distrito] &&
                distrito == d && catalogo.EsSeleccionValida(p.Id, m.Id, d.Id)) &&
            !catalogo.EsSeleccionValida("p-02", "m-0901") &&
            !catalogo.EsSeleccionValida("p-09", "m-0901", "dm-020402"),
            "Las relaciones deben ser válidas y los padres deben existir.");

        var dn = catalogo.DistritoNacional;
        Verificar(dn is { Id: "dn-01", CodigoOne: "010000", Tipo: TipoDivisionTerritorial.DistritoNacional, PadreId: null } &&
            catalogo.ObtenerMunicipios(dn.Id) is [{ Id: "m-0101", CodigoOne: "010100" }] &&
            catalogo.ObtenerDistritosMunicipales("m-0101").Count == 0 &&
            catalogo.ObtenerPorId("dm-010101") is null &&
            catalogo.ObtenerPorId("dm-090102")?.CodigoOne == "090102",
            "El Distrito Nacional tiene un municipio y su cabecera no cuenta como distrito municipal.");

        Verificar(catalogo.Buscar("  sAntO   doMingo de guzman ", dn.Id, TipoDivisionTerritorial.Municipio)
            is [{ Id: "m-0101", Nombre: "SANTO DOMINGO DE GUZMÁN" }] &&
            catalogo.Buscar(" jose contreras ", "m-0901", TipoDivisionTerritorial.DistritoMunicipal)
            is [{ Id: "dm-090102", Nombre: "JOSÉ CONTRERAS" }],
            "La búsqueda debe aceptar variantes de mayúsculas, acentos y espacios.");
        var homonimos = catalogo.Buscar("las lagunas", tipo: TipoDivisionTerritorial.DistritoMunicipal)
            .Where(d => d.Nombre == "LAS LAGUNAS").ToArray();
        Verificar(homonimos.Select(d => d.Id).ToHashSet().SetEquals(["dm-020402", "dm-090105"]) &&
            catalogo.Buscar("las lagunas", "p-09", TipoDivisionTerritorial.DistritoMunicipal).Contains(
                catalogo.ObtenerPorId("dm-090105")!) &&
            catalogo.Buscar("las lagunas", "p-09", TipoDivisionTerritorial.DistritoMunicipal).All(
                d => d.Id != "dm-020402") &&
            catalogo.Buscar("las lagunas", "p-inexistente").Count == 0,
            "Los homónimos deben distinguirse mediante sus códigos y sus antecesores.");

        string texto = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, ServicioTerritorial.RutaPaquete));
        using var documento = JsonDocument.Parse(texto);
        Verificar(documento.RootElement.GetProperty("divisiones").EnumerateArray().All(
            d => d.GetProperty("codigoOne").ValueKind == JsonValueKind.String &&
                d.GetProperty("tipo").ValueKind == JsonValueKind.String && !d.TryGetProperty("geometry", out _)),
            "El recurso debe contener códigos de texto y no debe incluir geometrías.");

        int aperturas = 0;
        var servicio = new ServicioTerritorial(() =>
        {
            Interlocked.Increment(ref aperturas);
            return AbrirTexto(texto);
        });
        var instancias = await Task.WhenAll(servicio.CargarAsync(), servicio.CargarAsync(), servicio.CargarAsync());
        Verificar(aperturas == 1 && instancias.All(c => ReferenceEquals(c, instancias[0])),
            "Cargas concurrentes deben compartir una sola lectura.");

        await RechazarAsync<JsonException>("{");
        await RechazarAsync<JsonException>(Modificar(texto, filas => filas[0]!["codigoOne"] = 10000));
        await RechazarAsync<InvalidDataException>(Modificar(texto, filas => filas.Add(filas[0]!.DeepClone())));
        await RechazarAsync<InvalidDataException>(Modificar(texto, filas => filas.RemoveAt(1)));
        await RechazarAsync<InvalidDataException>(Modificar(texto, filas =>
            filas.Single(f => (string?)f!["id"] == "m-0901")!["padreId"] = "p-02"));

        Console.WriteLine("Catálogo ONE 2021: formato, integridad, conteos, Distrito Nacional, homónimos y carga única.");
    }

    private static string Modificar(string texto, Action<JsonArray> cambiar)
    {
        var documento = JsonNode.Parse(texto)!;
        cambiar(documento["divisiones"]!.AsArray());
        return documento.ToJsonString();
    }

    private static async Task RechazarAsync<TException>(string texto) where TException : Exception
    {
        try { await new ServicioTerritorial(() => AbrirTexto(texto)).CargarAsync(); }
        catch (TException) { return; }
        throw new InvalidOperationException("El catálogo debe rechazar un recurso territorial inválido.");
    }

    private static Task<Stream> AbrirTexto(string texto) =>
        Task.FromResult<Stream>(new MemoryStream(Encoding.UTF8.GetBytes(texto)));

    private static void Verificar(bool condicion, string mensaje)
    {
        if (!condicion)
            throw new InvalidOperationException(mensaje);
    }
}
