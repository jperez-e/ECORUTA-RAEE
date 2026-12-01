using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;
using ECORUTA_RAEE.ViewModels;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

internal sealed class JornadasCampoPage : ContentPage
{
    private readonly VerticalStackLayout _lista = new() { Spacing = EspacioGrupo };
    private readonly Label _aviso = Texto("Cargando jornadas…");
    private readonly ScrollView _scroll;
    private IReadOnlyList<ResumenJornadaCampo>? _jornadas;
    private double _posicion;
    private bool _cargando;

    internal JornadasCampoPage()
    {
        Title = "Jornadas";
        Style = Estilo("CanvasVisual");
        _lista.Children.Add(_aviso);
        Content = _scroll = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = MargenPantalla, Spacing = EspacioGrupo,
                Children = { Cabecera("Jornadas programadas", "Consulta las jornadas disponibles y sus paradas."), _lista }
            }
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_cargando)
            return;
        _cargando = true;
        try
        {
            if (!await OperacionBaseDatos.EjecutarAsync(ActualizarAsync))
            {
                _aviso.Text = "No se pudieron actualizar las jornadas. Vuelve a abrir esta pestaña para reintentar.";
                if (!_lista.Children.Contains(_aviso))
                    _lista.Children.Insert(0, _aviso);
            }
        }
        finally { _cargando = false; }
    }

    protected override void OnDisappearing()
    {
        _posicion = _scroll.ScrollY;
        base.OnDisappearing();
    }

    private async Task ActualizarAsync()
    {
        var jornadas = await JornadaService.Instancia.ObtenerPortadaCampoAsync();
        if (_jornadas?.SequenceEqual(jornadas) == true)
        {
            _lista.Children.Remove(_aviso);
            if (_posicion > 0 && _scroll.ScrollY != _posicion)
                await _scroll.ScrollToAsync(0, _posicion, animated: false);
            return;
        }

        _jornadas = jornadas;
        _lista.Children.Clear();
        if (jornadas.Count == 0)
            _lista.Children.Add(Tarjeta(ConIcono("calendario", Texto("No hay jornadas programadas disponibles."))));
        foreach (var jornada in jornadas)
        {
            var totales = new Grid
            {
                ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star), new(GridLength.Star) }, ColumnSpacing = 6
            };
            totales.Add(Texto(jornada.ParadasVisibles));
            totales.Add(Texto(ParadaCampo.UnidadesVisibles(jornada.Unidades)), 1, 0);
            totales.Add(Texto($"{jornada.Peso:0.##} kg estimados"), 2, 0);
            _lista.Children.Add(Tarjeta(ConIcono("camion", Texto(jornada.ZonaVisible, "TituloVisual")),
                Texto(jornada.TipoAgrupacion),
                EstadoVisual("Programada", "azul"),
                ConIcono("calendario", Texto(jornada.Fecha.ToString("d 'de' MMMM 'de' yyyy"))),
                totales, EstadoVisual(jornada.EstadoOrden, jornada.Orden == EstadoOrdenCampo.Vigente ? "verde" : "ambar"),
                Boton("Ver jornada", () => Navigation.PushModalAsync(DetalleCampoPage.ParaJornada(jornada.Id)), true)));
        }
        if (_posicion > 0)
            await _scroll.ScrollToAsync(0, _posicion, animated: false);
    }
}
