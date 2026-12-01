using CommunityToolkit.Mvvm.ComponentModel;
using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;

namespace ECORUTA_RAEE.ViewModels;

internal sealed class TerritorioSolicitudViewModel : ObservableObject
{
    private CatalogoTerritorial? _catalogo;
    internal DivisionTerritorial? Provincia { get; private set; }
    internal DivisionTerritorial? Municipio { get; private set; }
    internal DivisionTerritorial? Distrito { get; private set; }
    internal string Sector { get; private set; } = "";
    internal string ErrorProvincia { get; private set; } = "";
    internal string ErrorMunicipio { get; private set; } = "";
    internal string ErrorDistrito { get; private set; } = "";
    internal string ErrorSector { get; private set; } = "";

    internal IReadOnlyList<DivisionTerritorial> Provincias => _catalogo?.ObtenerProvincias() ?? [];
    internal IReadOnlyList<DivisionTerritorial> Municipios => Provincia is { } p ? _catalogo!.ObtenerMunicipios(p.Id) : [];
    internal IReadOnlyList<DivisionTerritorial> Distritos => Municipio is { } m ? _catalogo!.ObtenerDistritosMunicipales(m.Id) : [];
    internal bool OcultarMunicipio => Provincia?.Tipo == TipoDivisionTerritorial.DistritoNacional;
    internal bool HaySeleccion => Provincia is not null || Municipio is not null || Distrito is not null;
    internal (string?, string?, string?) Identidad => (Provincia?.Id, Municipio?.Id, Distrito?.Id);
    internal DireccionTerritorial Direccion => new(Municipio?.Id, Distrito?.Id, Sector);
    internal string Resumen => Municipio is null ? "" : Direccion.Formatear(_catalogo);
    internal ContextoTerritorialMapa? ContextoMapa => _catalogo is { } catalogo && Provincia is { } provincia
        ? new(catalogo, provincia, Municipio, Distrito) : null;

    internal void AplicarSugerencia(TerritorioGeocodificado sugerencia)
    {
        if (_catalogo?.EsSeleccionValida(sugerencia.Provincia.Id, sugerencia.Municipio.Id, sugerencia.Distrito?.Id) != true)
            return;
        Provincia = sugerencia.Provincia;
        Municipio = sugerencia.Municipio;
        Distrito = sugerencia.Distrito;
        LimpiarErrores();
        Notificar();
    }

    internal void Cargar(CatalogoTerritorial catalogo, SolicitudRecoleccion? original)
    {
        _catalogo = catalogo;
        Municipio = catalogo.ObtenerPorId(original?.MunicipioTerritorialId);
        Provincia = catalogo.ObtenerPorId(Municipio?.PadreId);
        Distrito = catalogo.ObtenerPorId(original?.DistritoMunicipalId);
        Sector = original?.SectorLocalidad ?? original?.SectorOtraZona ?? "";
        LimpiarErrores();
        Notificar();
    }

    internal void ElegirProvincia(DivisionTerritorial? provincia)
    {
        if (Provincia == provincia)
            return;
        Provincia = provincia;
        Municipio = OcultarMunicipio ? Municipios.Single() : null;
        Distrito = null;
        LimpiarErrores();
        Notificar();
    }

    internal void ElegirMunicipio(DivisionTerritorial? municipio)
    {
        if (Municipio == municipio)
            return;
        Municipio = municipio;
        Distrito = null;
        ErrorMunicipio = ErrorDistrito = "";
        Notificar();
    }

    internal void ElegirDistrito(DivisionTerritorial? distrito)
    {
        if (Distrito == distrito)
            return;
        Distrito = distrito;
        ErrorDistrito = "";
        Notificar();
    }

    internal void EscribirSector(string? sector)
    {
        if (Sector == (sector ?? ""))
            return;
        Sector = sector ?? "";
        ErrorSector = "";
        Notificar();
    }

    internal bool Validar(bool obligatorio)
    {
        LimpiarErrores();
        if (!obligatorio && !HaySeleccion)
        {
            Notificar();
            return true;
        }

        if (Provincia is null)
            ErrorProvincia = "Selecciona la provincia o el Distrito Nacional.";
        else if (Municipio is null || _catalogo?.EsSeleccionValida(Provincia.Id, Municipio.Id) != true)
            ErrorMunicipio = "Selecciona un municipio de la provincia.";
        else if (Distrito is not null && !_catalogo.EsSeleccionValida(Provincia.Id, Municipio.Id, Distrito.Id))
            ErrorDistrito = "Selecciona un distrito municipal del municipio.";
        if (Sector.Trim().Length is 0 or > DireccionTerritorial.LongitudMaximaSector)
            ErrorSector = "Escribe el sector o localidad (hasta 100 caracteres).";
        Notificar();
        return ErrorProvincia.Length + ErrorMunicipio.Length + ErrorDistrito.Length + ErrorSector.Length == 0;
    }

    private void LimpiarErrores() => ErrorProvincia = ErrorMunicipio = ErrorDistrito = ErrorSector = "";
    private void Notificar() => OnPropertyChanged(string.Empty);
}
