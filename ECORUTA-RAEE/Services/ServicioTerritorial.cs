using System.Text.Json;
using System.Text.Json.Serialization;
using ECORUTA_RAEE.Models;
using Microsoft.Maui.Storage;

namespace ECORUTA_RAEE.Services;

internal sealed class ServicioTerritorial
{
    internal const string RutaPaquete = "Territorio/rd-one-2021.json";
    internal static ServicioTerritorial Instancia { get; } =
        new(() => FileSystem.OpenAppPackageFileAsync(RutaPaquete));

    private readonly Lazy<Task<CatalogoTerritorial>> _catalogo;

    internal ServicioTerritorial(Func<Task<Stream>> abrirRecurso)
    {
        ArgumentNullException.ThrowIfNull(abrirRecurso);
        _catalogo = new(() => LeerAsync(abrirRecurso));
    }

    internal Task<CatalogoTerritorial> CargarAsync() => _catalogo.Value;

    internal CatalogoTerritorial? CatalogoCargado =>
        _catalogo.IsValueCreated && _catalogo.Value.IsCompletedSuccessfully ? _catalogo.Value.Result : null;

    private static async Task<CatalogoTerritorial> LeerAsync(Func<Task<Stream>> abrirRecurso)
    {
        await using var recurso = await abrirRecurso().ConfigureAwait(false);
        var datos = await JsonSerializer.DeserializeAsync(
            recurso, JsonTerritorioContext.Default.DatosCatalogoTerritorial).ConfigureAwait(false)
            ?? throw new InvalidDataException("El recurso territorial no contiene un catálogo.");
        return new CatalogoTerritorial(datos);
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(DatosCatalogoTerritorial))]
internal sealed partial class JsonTerritorioContext : JsonSerializerContext
{
}
