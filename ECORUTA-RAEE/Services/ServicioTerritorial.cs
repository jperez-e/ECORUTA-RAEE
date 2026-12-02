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

    private readonly Func<Task<Stream>> _abrirRecurso;
    private readonly object _acceso = new();
    private Task<CatalogoTerritorial>? _catalogo;

    internal ServicioTerritorial(Func<Task<Stream>> abrirRecurso)
    {
        ArgumentNullException.ThrowIfNull(abrirRecurso);
        _abrirRecurso = abrirRecurso;
    }

    internal Task<CatalogoTerritorial> CargarAsync()
    {
        lock (_acceso)
        {
            if (_catalogo is null || _catalogo.IsFaulted || _catalogo.IsCanceled)
                _catalogo = LeerAsync(_abrirRecurso);
            return _catalogo;
        }
    }

    internal CatalogoTerritorial? CatalogoCargado =>
        Volatile.Read(ref _catalogo) is { IsCompletedSuccessfully: true } tarea ? tarea.Result : null;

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
