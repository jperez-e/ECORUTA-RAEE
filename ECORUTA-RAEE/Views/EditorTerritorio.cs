using System.Collections;
using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.ViewModels;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

public sealed class EditorTerritorio : ContentView
{
    private readonly Picker _provincia = new() { Title = "Selecciona una provincia" };
    private readonly Picker _municipio = new() { Title = "Selecciona un municipio" };
    private readonly Picker _distrito = new() { Title = "Sin distrito municipal" };
    private readonly Entry _sector = new()
    {
        Placeholder = "Nombre del sector o localidad", MaxLength = DireccionTerritorial.LongitudMaximaSector,
        Style = Estilo("CampoVisual")
    };
    private readonly Button _quitarDistrito = new() { Text = "Quitar distrito municipal", Style = Estilo("QuietAction") };
    private readonly (VerticalStackLayout Pila, MarcoCampo Marco, Label Error) _campoProvincia, _campoMunicipio, _campoDistrito, _campoSector;
    private TerritorioSolicitudViewModel? _modelo;
    private bool _sincronizando;

    public EditorTerritorio()
    {
        _campoProvincia = Campo("Provincia o Distrito Nacional *", _provincia);
        _campoMunicipio = Campo("Municipio *", _municipio);
        _campoDistrito = Campo("Distrito municipal (si corresponde)", _distrito);
        _campoSector = Campo("Sector o localidad *", _sector);
        foreach (var picker in new[] { _provincia, _municipio, _distrito })
            picker.ItemDisplayBinding = Binding.Create(static (DivisionTerritorial division) => division.NombreVisible);
        _provincia.SelectedIndexChanged += (_, _) => { if (!_sincronizando) _modelo?.ElegirProvincia(_provincia.SelectedItem as DivisionTerritorial); };
        _municipio.SelectedIndexChanged += (_, _) => { if (!_sincronizando) _modelo?.ElegirMunicipio(_municipio.SelectedItem as DivisionTerritorial); };
        _distrito.SelectedIndexChanged += (_, _) => { if (!_sincronizando) _modelo?.ElegirDistrito(_distrito.SelectedItem as DivisionTerritorial); };
        _sector.TextChanged += (_, _) => { if (!_sincronizando) _modelo?.EscribirSector(_sector.Text); };
        _quitarDistrito.Clicked += (_, _) => _modelo?.ElegirDistrito(null);
        _campoDistrito.Pila.Add(_quitarDistrito);
        Content = new VerticalStackLayout
        {
            Spacing = 8, Children = { _campoProvincia.Pila, _campoMunicipio.Pila, _campoDistrito.Pila, _campoSector.Pila }
        };
    }

    internal void Usar(TerritorioSolicitudViewModel modelo)
    {
        _modelo = modelo;
        modelo.PropertyChanged += (_, _) => Actualizar();
        Actualizar();
    }

    internal VisualElement? PrimerCampoConError => _modelo is not { } m ? null
        : m.ErrorProvincia.Length != 0 ? _provincia : m.ErrorMunicipio.Length != 0 ? _municipio
        : m.ErrorDistrito.Length != 0 ? _distrito : m.ErrorSector.Length != 0 ? _sector : null;

    private void Actualizar()
    {
        if (_modelo is not { } m)
            return;
        _sincronizando = true;
        try
        {
            Ajustar(_provincia, m.Provincias, m.Provincia);
            Ajustar(_municipio, m.Municipios, m.Municipio);
            Ajustar(_distrito, m.Distritos, m.Distrito);
            _campoMunicipio.Pila.IsVisible = !m.OcultarMunicipio;
            _municipio.IsEnabled = m.Provincia is not null;
            _campoDistrito.Pila.IsVisible = m.Distritos.Count > 0;
            _quitarDistrito.IsVisible = m.Distrito is not null;
            _sector.Text = m.Sector;
            Error(_campoProvincia, m.ErrorProvincia);
            Error(_campoMunicipio, m.ErrorMunicipio);
            Error(_campoDistrito, m.ErrorDistrito);
            Error(_campoSector, m.ErrorSector);
        }
        finally { _sincronizando = false; }
    }

    private static void Ajustar(Picker picker, IReadOnlyList<DivisionTerritorial> opciones, DivisionTerritorial? seleccion)
    {
        if (!ReferenceEquals(picker.ItemsSource, opciones))
            picker.ItemsSource = opciones as IList ?? opciones.ToArray();
        if (!Equals(picker.SelectedItem, seleccion))
            picker.SelectedItem = seleccion;
    }

    private static (VerticalStackLayout, MarcoCampo, Label) Campo(string etiqueta, View control)
    {
        SemanticProperties.SetDescription(control, etiqueta.TrimEnd(' ', '*'));
        var marco = new MarcoCampo { Content = control };
        var error = Texto("", "FieldError");
        return (new VerticalStackLayout { Spacing = 4, Children = { Texto(etiqueta, "FieldLabel"), marco, error } }, marco, error);
    }

    private static void Error((VerticalStackLayout Pila, MarcoCampo Marco, Label Error) campo, string mensaje)
    {
        campo.Marco.Error = mensaje;
        campo.Error.Text = mensaje;
        campo.Error.IsVisible = mensaje.Length != 0;
    }
}
