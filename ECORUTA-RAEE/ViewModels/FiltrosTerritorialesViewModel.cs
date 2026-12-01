using CommunityToolkit.Mvvm.ComponentModel;
using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;

namespace ECORUTA_RAEE.ViewModels;

public sealed record OpcionFiltroTerritorial(string Nombre, string? Id = null, bool Historicas = false);

public sealed partial class FiltrosTerritorialesViewModel : ObservableObject
{
    private static readonly OpcionFiltroTerritorial Todas = new("Todas las provincias");
    private static readonly OpcionFiltroTerritorial TodosMunicipios = new("Todos los municipios");
    private static readonly OpcionFiltroTerritorial TodosDistritos = new("Todos los distritos");
    private CatalogoTerritorial? _catalogo;
    private bool _actualizando;
    internal event Action? Cambio;

    [ObservableProperty] private IReadOnlyList<OpcionFiltroTerritorial> provincias = [Todas];
    [ObservableProperty] private IReadOnlyList<OpcionFiltroTerritorial> municipios = [TodosMunicipios];
    [ObservableProperty] private IReadOnlyList<OpcionFiltroTerritorial> distritos = [TodosDistritos];
    [ObservableProperty] private OpcionFiltroTerritorial? provincia = Todas;
    [ObservableProperty] private OpcionFiltroTerritorial? municipio = TodosMunicipios;
    [ObservableProperty] private OpcionFiltroTerritorial? distrito = TodosDistritos;

    public bool MostrarMunicipios => Municipios.Count > 1 && Provincia?.Id != _catalogo?.DistritoNacional.Id;
    public bool MostrarDistritos => Distritos.Count > 1;
    public bool MostrarNotaDistrito => Distrito?.Id is not null;
    internal AmbitoTerritorial Ambito => new(Provincia?.Id, Municipio?.Id, Distrito?.Id, Provincia?.Historicas == true);
    public string Resumen => Distrito?.Id is not null ? Distrito.Nombre : Municipio?.Id is not null ? Municipio.Nombre
        : Provincia is { Id: not null } or { Historicas: true } ? Provincia.Nombre : "Todos los territorios";

    internal void Cargar(CatalogoTerritorial catalogo)
    {
        if (_catalogo is not null)
            return;
        _catalogo = catalogo;
        Provincias = [Todas, new("Históricas sin territorio confirmado", Historicas: true),
            .. Opciones(catalogo.ObtenerProvincias())];
        Provincia ??= Todas;
    }

    internal void Restablecer() => Provincia = Todas;

    internal bool PuedeExplorar(string? id)
    {
        if (Ambito.Historicas || Ambito.Distrito is not null)
            return false;
        if (Ambito.Provincia is null)
            return Provincias.Any(o => id is null ? o.Historicas : o.Id == id);
        if (Ambito.Municipio is null)
            return MostrarMunicipios && id is not null && Municipios.Any(o => o.Id == id);
        return id is not null && Distritos.Any(o => o.Id == id);
    }

    internal void Explorar(string? id)
    {
        if (!PuedeExplorar(id))
            return;
        if (Ambito.Provincia is null)
            Provincia = Provincias.First(o => id is null ? o.Historicas : o.Id == id);
        else if (Ambito.Municipio is null)
            Municipio = Municipios.First(o => o.Id == id);
        else
            Distrito = Distritos.First(o => o.Id == id);
    }

    internal void Subir()
    {
        if (Ambito.Distrito is not null)
            Distrito = TodosDistritos;
        else if (Ambito.Municipio is not null)
            Municipio = TodosMunicipios;
        else
            Restablecer();
    }

    partial void OnProvinciaChanged(OpcionFiltroTerritorial? value)
    {
        if (_actualizando || value is null)
            return;
        _actualizando = true;
        try
        {
            Municipios = [TodosMunicipios, .. Opciones(value.Id is { } id ? _catalogo!.ObtenerMunicipios(id) : [])];
            Municipio = TodosMunicipios;
            ActualizarDistritos();
        }
        finally { _actualizando = false; }
        NotificarCambio();
    }

    partial void OnMunicipioChanged(OpcionFiltroTerritorial? value)
    {
        if (_actualizando || value is null)
            return;
        _actualizando = true;
        try { ActualizarDistritos(); }
        finally { _actualizando = false; }
        NotificarCambio();
    }

    partial void OnDistritoChanged(OpcionFiltroTerritorial? value)
    {
        if (!_actualizando && value is not null)
            NotificarCambio();
    }

    private void ActualizarDistritos()
    {
        Distritos = [TodosDistritos, .. Opciones(Municipio?.Id is { } id ? _catalogo!.ObtenerDistritosMunicipales(id) : [])];
        Distrito = TodosDistritos;
    }

    private void NotificarCambio()
    {
        OnPropertyChanged(nameof(MostrarMunicipios));
        OnPropertyChanged(nameof(MostrarDistritos));
        OnPropertyChanged(nameof(MostrarNotaDistrito));
        OnPropertyChanged(nameof(Resumen));
        Cambio?.Invoke();
    }

    private static IEnumerable<OpcionFiltroTerritorial> Opciones(IEnumerable<DivisionTerritorial> divisiones) =>
        divisiones.Select(d => new OpcionFiltroTerritorial(d.NombreVisible, d.Id));
}
