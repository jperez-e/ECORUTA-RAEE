using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.ViewModels;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

internal sealed class SolicitudesCiudadanasPage : ContentPage
{
    private readonly SolicitudesCiudadanasViewModel _vm = new();
    private readonly CollectionView _listado;
    private int? _inicioVisible;

    internal SolicitudesCiudadanasPage()
    {
        Title = "Mis solicitudes";
        Style = Estilo("CanvasVisual");
        BindingContext = _vm;
        var buscar = new SearchBar { Placeholder = "Buscar código, territorio o dirección" };
        var filtros = new FiltrosTerritorialesView { BindingContext = _vm.Territorio,
            RestablecerCommand = _vm.RestablecerFiltrosCommand, AlturaMaximaCampos = 192 };
        filtros.Destacar();
        SemanticProperties.SetDescription(buscar, "Buscar mis solicitudes");
        buscar.SetBinding(SearchBar.TextProperty, nameof(_vm.TextoBusqueda), BindingMode.TwoWay);
        var rango = Texto("");
        rango.SetBinding(Label.TextProperty, nameof(_vm.ResumenBusqueda));
        var carga = new IndicadorCargaVisual { Mensaje = "Cargando solicitudes…" };
        carga.SetBinding(IndicadorCargaVisual.OcupadoProperty, nameof(_vm.Cargando));
        var aviso = Texto("");
        aviso.SetBinding(Label.TextProperty, nameof(_vm.Aviso));
        var reintentar = new Button { Text = "Reintentar", Style = Estilo("CompactAction"), Command = _vm.ReintentarCommand };
        var error = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 8, IsVisible = false };
        error.Add(aviso);
        error.Add(reintentar, 1);
        error.SetBinding(IsVisibleProperty, nameof(_vm.HayAviso));

        var estadoVacio = new MensajeVisual { Icono = "panel" };
        estadoVacio.SetBinding(MensajeVisual.TituloProperty, nameof(_vm.TituloListaVacia));
        estadoVacio.SetBinding(MensajeVisual.DescripcionProperty, nameof(_vm.DescripcionListaVacia));
        estadoVacio.BindingContext = _vm;
        estadoVacio.SetBinding(IsVisibleProperty, nameof(_vm.MostrarVacio));
        _listado = new CollectionView
        {
            SelectionMode = SelectionMode.None, EmptyView = estadoVacio,
            ItemSizingStrategy = ItemSizingStrategy.MeasureAllItems, VerticalOptions = LayoutOptions.Fill,
            ItemsUpdatingScrollMode = ItemsUpdatingScrollMode.KeepScrollOffset,
            ItemTemplate = new DataTemplate(() => new TarjetaPaginada(Navigation))
        };
        _listado.SetBinding(ItemsView.ItemsSourceProperty, nameof(_vm.Solicitudes));
        _listado.Scrolled += (_, e) =>
        {
            if (e.FirstVisibleItemIndex >= 0 && e.FirstVisibleItemIndex < _vm.Solicitudes.Count)
                _inicioVisible = _vm.Solicitudes[e.FirstVisibleItemIndex].Solicitud.Id;
        };
        _vm.PaginaCargada += RestaurarPosicion;

        var contenido = new Grid
        {
            Padding = new Thickness(MargenPantalla.Left, 8, MargenPantalla.Right, 0),
            RowDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) }
        };
        contenido.Add(new VerticalStackLayout
        {
            Spacing = 8,
            Margin = new Thickness(0, 0, 0, 8),
            Children =
            {
                new Border { Style = Estilo("CabeceraVisual"), Content = new VerticalStackLayout
                {
                    Children = { Texto("Tus solicitudes", "HeroTitle"), Texto("Consulta el estado y coordina la recogida.", "HeroSupporting") }
                } },
                new MarcoCampo { Content = buscar }, filtros, rango, carga, error
            }
        }, 0, 0);
        contenido.Add(_listado, 0, 1);
        contenido.Add(new ControlesPaginacion(), 0, 2);
        Content = contenido;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.ActivarAsync();
    }

    protected override void OnDisappearing()
    {
        _vm.Desactivar();
        base.OnDisappearing();
    }

    private void RestaurarPosicion(bool volverAlInicio)
    {
        if (volverAlInicio)
            _inicioVisible = null;
        var fila = _vm.Solicitudes.FirstOrDefault(s => s.Solicitud.Id == _inicioVisible) ?? _vm.Solicitudes.FirstOrDefault();
        if (fila is not null)
            _listado.ScrollTo(fila, position: ScrollToPosition.Start, animate: false);
    }

    private sealed class TarjetaPaginada(INavigation navegacion) : ContentView
    {
        protected override void OnBindingContextChanged()
        {
            base.OnBindingContextChanged();
            Content = BindingContext is ResumenSolicitudCiudadana fila ? TarjetaSolicitudVisual.Ciudadana(fila, navegacion) : null;
        }
    }
}
