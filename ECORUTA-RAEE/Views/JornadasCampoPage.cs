using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;
using ECORUTA_RAEE.ViewModels;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

internal sealed class JornadasCampoPage : ContentPage
{
    private readonly CollectionView _lista = new()
    {
        SelectionMode = SelectionMode.None, ItemSizingStrategy = ItemSizingStrategy.MeasureAllItems,
        ItemsUpdatingScrollMode = ItemsUpdatingScrollMode.KeepScrollOffset
    };
    private readonly IndicadorCargaVisual _carga = new() { Mensaje = "Cargando jornadas…" };
    private readonly ContentView _error = new();
    private IReadOnlyList<ResumenJornadaCampo>? _jornadas;
    private int _primeraFila;
    private bool _cargando;
    private bool _visible;
    private bool _navegando;

    internal JornadasCampoPage()
    {
        Title = "Jornadas";
        Style = Estilo("CanvasVisual");
        _lista.ItemTemplate = new DataTemplate(() => new Fila(this));
        _lista.Header = new EncabezadoSeccionVisual { Titulo = "Jornadas programadas",
            Descripcion = "Recogidas disponibles para consulta de campo.", Margin = new Thickness(0, 0, 0, 8) };
        _lista.Scrolled += (_, e) =>
        {
            if (e.FirstVisibleItemIndex >= 0)
                _primeraFila = e.FirstVisibleItemIndex;
        };
        var vista = new Grid { Padding = MargenPantalla, RowDefinitions = { new(GridLength.Auto), new(GridLength.Star) } };
        vista.Add(new VerticalStackLayout { Children = { _carga, _error } });
        vista.Add(_lista, row: 1);
        Content = vista;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _visible = true;
        await ActualizarAsync();
    }

    protected override void OnDisappearing()
    {
        _visible = false;
        base.OnDisappearing();
    }

    private async Task ActualizarAsync()
    {
        if (_cargando)
            return;
        _cargando = true;
        _carga.Ocupado = true;
        _error.Content = null;
        try
        {
            IReadOnlyList<ResumenJornadaCampo> jornadas = [];
            bool correcta = await OperacionBaseDatos.EjecutarAsync(async () =>
                jornadas = await JornadaService.Instancia.ObtenerPortadaCampoAsync());
            if (!_visible)
                return;
            if (!correcta)
            {
                _jornadas = null;
                _lista.ItemsSource = null;
                _lista.EmptyView = null;
                _error.Content = Tarjeta(new MensajeVisual { Titulo = "No se pudieron cargar las jornadas", Tono = TonoVisual.Error },
                    Boton("Reintentar", ActualizarAsync));
                return;
            }
            if (_jornadas?.SequenceEqual(jornadas) == true)
                return;
            _jornadas = jornadas;
            _lista.EmptyView = jornadas.Count == 0
                ? new MensajeVisual { Titulo = "Sin jornadas programadas", Descripcion = "Las próximas jornadas disponibles aparecerán aquí.", Icono = "calendario" }
                : null;
            int posicion = _primeraFila;
            _lista.ItemsSource = jornadas;
            if (posicion > 0 && posicion < jornadas.Count)
                _lista.ScrollTo(posicion, position: ScrollToPosition.Start, animate: false);
        }
        finally { _cargando = _carga.Ocupado = false; }
    }

    private async Task AbrirAsync(int id)
    {
        if (_navegando || Navigation.ModalStack.Count > 0)
            return;
        _navegando = true;
        try { await Navigation.PushModalAsync(DetalleCampoPage.ParaJornada(id)); }
        finally { _navegando = false; }
    }

    private sealed class Fila(JornadasCampoPage pagina) : ContentView
    {
        protected override void OnBindingContextChanged()
        {
            base.OnBindingContextChanged();
            Content = BindingContext is ResumenJornadaCampo j
                ? JornadasVisuales.Ficha(j, cancelada: false, () => pagina.AbrirAsync(j.Id)) : null;
            Margin = new Thickness(0, 0, 0, DisenoVisual.Espacio);
        }
    }
}
