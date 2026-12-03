using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.ViewModels;
using static ECORUTA_RAEE.Views.DisenoVisual;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

public partial class JornadasPage : ContentPage
{
    private const string Disponibilidad = "Disponibilidad";
    private const string Programadas = "Programadas";
    private const string Canceladas = "Canceladas";
    private const string EnCurso = "En curso";
    private const string Finalizadas = "Finalizadas";
    private readonly JornadasViewModel _viewModel = new();
    private SelectorJornadasVisual Selector = null!;
    private int _primeraFila;
    private bool _listaCargada;
    private bool _visible;
    private bool _cargandoFiltro;

    public JornadasPage()
    {
        InitializeComponent();
        BindingContext = _viewModel;
        Listado.ItemTemplate = new DataTemplate(() => new Fila(this));
        Selector = new SelectorJornadasVisual([Disponibilidad, Programadas, EnCurso, Finalizadas, Canceladas], Disponibilidad);
        SelectorHost.Content = Selector;
        FiltroRecolector.SelectedIndexChanged += (_, _) =>
        {
            if (_cargandoFiltro)
                return;
            _primeraFila = 0;
            Mostrar();
        };
        Selector.SeleccionCambiada += (_, _) =>
        {
            _primeraFila = 0;
            Mostrar();
        };
        _viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(JornadasViewModel.Zonas) && _listaCargada && !_viewModel.Ocupado)
            {
                _primeraFila = 0;
                Mostrar();
            }
            if (e.PropertyName == nameof(JornadasViewModel.Ocupado) && !_viewModel.Ocupado)
            {
                _listaCargada = true;
                CargarFiltroRecolectores();
                Mostrar();
            }
        };
    }

    private void CargarFiltroRecolectores()
    {
        var vigente = FiltroRecolector.SelectedItem as FiltroRecolectorJornada;
        var opciones = _viewModel.FiltrosRecolectores.ToArray();
        _cargandoFiltro = true;
        FiltroRecolector.ItemsSource = opciones;
        FiltroRecolector.SelectedItem = opciones.FirstOrDefault(f => vigente is not null &&
            f.Id == vigente.Id && f.SoloPendientes == vigente.SoloPendientes) ?? opciones[0];
        _cargandoFiltro = false;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _visible = true;
        await _viewModel.CargarPantallaAsync();
    }

    protected override void OnDisappearing()
    {
        _visible = false;
        base.OnDisappearing();
    }

    private void Listado_Scrolled(object? sender, ItemsViewScrolledEventArgs e)
    {
        if (e.FirstVisibleItemIndex >= 0)
            _primeraFila = e.FirstVisibleItemIndex;
    }

    private void Mostrar()
    {
        if (!_visible)
            return;
        var seccion = Selector.Seleccion;
        Filtros.IsVisible = seccion == Disponibilidad;
        MarcoRecolector.IsVisible = seccion != Disponibilidad;
        Aviso.IsVisible = _viewModel.ErrorCarga.Length > 0;
        if (Aviso.IsVisible)
        {
            Aviso.Content = Tarjeta(new MensajeVisual { Titulo = _viewModel.ErrorCarga, Tono = TonoVisual.Error },
                Boton("Reintentar", _viewModel.CargarPantallaAsync));
            Listado.ItemsSource = null;
            Listado.Header = Listado.EmptyView = null;
            return;
        }

        var cabecera = new VerticalStackLayout { Spacing = Espacio, Margin = new Thickness(0, 0, 0, Espacio) };
        cabecera.Add(JornadasVisuales.Encabezado("Jornadas y recogidas",
            seccion == Disponibilidad ? "Disponibilidad territorial y programación" : "Supervisa las jornadas por estado"));
        object[] filas;
        string vacio;
        if (seccion == Disponibilidad)
        {
            filas = _viewModel.Zonas.Cast<object>().ToArray();
            vacio = _viewModel.FiltroTerritorial is { ProvinciaId: not null } or { SoloHistoricas: true }
                ? "Sin solicitudes elegibles para este filtro" : "Sin solicitudes elegibles para programar";
            cabecera.Add(Distribuir(Metrica("Grupos listos · total", "listo", _viewModel.ZonasListas),
                Metrica("Próximos al umbral · total", "umbral", _viewModel.ZonasProximas, "ambar")));
            cabecera.Add(Texto($"Umbrales vigentes · {_viewModel.CriteriosVigentes}", "VisualCaption"));
            if (!_viewModel.Zonas.Any(z => z.Lista) && filas.Length > 0)
                cabecera.Add(MensajeVisual.Crear("Ningún grupo alcanza todavía un umbral en este filtro", "", "umbral", TonoVisual.Ambar));
            if (_viewModel.HaySolicitudesSinZona)
                cabecera.Add(Texto(_viewModel.SolicitudesSinZonaVisibles, "VisualCaption"));
            if (_viewModel.UbicacionesPendientes > 0)
                cabecera.Add(Texto($"Ubicaciones pendientes · {_viewModel.UbicacionesPendientes}", "VisualCaption"));
        }
        else
        {
            bool canceladas = seccion == Canceladas;
            var filtro = FiltroRecolector.SelectedItem as FiltroRecolectorJornada;
            string estado = seccion switch
            {
                Canceladas => JornadaRecoleccion.Cancelada, EnCurso => JornadaRecoleccion.EnCurso,
                Finalizadas => JornadaRecoleccion.Finalizada, _ => JornadaRecoleccion.Programada
            };
            filas = _viewModel.Jornadas.Where(j => j.Estado == estado)
                .Where(j => _viewModel.Resumenes.TryGetValue(j.Id, out var resumen) && (filtro switch
                {
                    { SoloPendientes: true } => estado == JornadaRecoleccion.Programada && resumen.RecolectorId is null,
                    { Id: int id } => resumen.RecolectorId == id,
                    _ => true
                }))
                .Cast<object>().ToArray();
            vacio = filtro is { Id: not null } or { SoloPendientes: true } ? "Sin jornadas que coincidan con el filtro"
                : $"Sin jornadas en esta sección";
            cabecera.Add(Distribuir(Metrica("Programadas", "calendario", _viewModel.JornadasProgramadas, "azul"),
                Metrica("Canceladas", "cancelada", _viewModel.JornadasCanceladas, "gris")));
        }
        Listado.Header = cabecera;
        Listado.EmptyView = _listaCargada ? new MensajeVisual { Titulo = vacio, Icono = "calendario" } : null;
        int posicion = _primeraFila;
        Listado.ItemsSource = filas;
        if (posicion > 0 && posicion < filas.Length)
            Dispatcher.Dispatch(() => Listado.ScrollTo(posicion, position: ScrollToPosition.Start, animate: false));
    }

    private View CrearGrupo(AvanceZona grupo)
    {
        var datos = grupo.Datos;
        View estado = grupo.Lista || grupo.Proxima
            ? new EtiquetaEstadoVisual { Estado = grupo.Lista ? EstadoOperativoVisual.Disponible : EstadoOperativoVisual.ProximaAlUmbral }
            : MensajeVisual.Crear("Por debajo del umbral", "", "umbral", TonoVisual.Neutro, compacto: true);
        return Tarjeta(new FilaInformacionVisual { Titulo = datos.ZonaVisible, Descripcion = datos.TipoAgrupacion, Icono = "punto" },
            estado, new MedidorUmbralesVisual { Cantidad = datos.Cantidad, MetaCantidad = datos.Umbrales.Cantidad,
                Peso = datos.Peso, MetaPeso = datos.Umbrales.Peso },
            Boton(grupo.Lista ? "Preparar jornada" : "Ver solicitudes",
                () => _viewModel.PrevisualizarCommand.ExecuteAsync(datos), grupo.Lista));
    }

    private sealed class Fila(JornadasPage pagina) : ContentView
    {
        protected override void OnBindingContextChanged()
        {
            base.OnBindingContextChanged();
            Content = BindingContext switch
            {
                AvanceZona grupo => pagina.CrearGrupo(grupo),
                JornadaRecoleccion j when pagina._viewModel.Resumenes.TryGetValue(j.Id, out var resumen) =>
                    JornadasVisuales.Ficha(resumen, j.Estado == JornadaRecoleccion.Cancelada,
                        () => pagina._viewModel.AbrirCommand.ExecuteAsync(j), mostrarResponsable: true),
                _ => null
            };
            Margin = new Thickness(0, 0, 0, Espacio);
        }
    }
}
