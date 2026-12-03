using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.ViewModels;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

public partial class SolicitudesPage : ContentPage, IQueryAttributable
{
    private readonly SolicitudesViewModel _viewModel;
    private int? _inicioVisible;
    private bool _ocupada;

    public SolicitudesPage()
    {
        InitializeComponent();
        BindingContext = _viewModel = new SolicitudesViewModel();
        FiltroTerritorio.BindingContext = _viewModel.Territorio;
        FiltroTerritorio.RestablecerCommand = _viewModel.RestablecerFiltrosCommand;
        var estado = new Picker { Title = "Estado operativo", ItemsSource = _viewModel.Filtros.ToArray(), BindingContext = _viewModel };
        SemanticProperties.SetDescription(estado, "Estado operativo de las solicitudes");
        estado.SetBinding(Picker.SelectedIndexProperty, nameof(SolicitudesViewModel.FiltroSeleccionado), BindingMode.TwoWay);
        FiltroTerritorio.Destacar(new MarcoCampo { Content = estado });
        Listado.ItemTemplate = new DataTemplate(() => new FilaGestion(this));
        _viewModel.PaginaCargada += RestaurarPosicion;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("Filtro", out var valor) && valor is FiltroGestion filtro)
        {
            _inicioVisible = null;
            _viewModel.AbrirFiltro(filtro);
        }
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.ActivarAsync();
    }

    protected override void OnDisappearing()
    {
        _viewModel.Desactivar();
        base.OnDisappearing();
    }

    private void RestaurarPosicion(bool volverAlInicio)
    {
        if (volverAlInicio)
            _inicioVisible = null;
        var fila = _viewModel.Solicitudes.FirstOrDefault(s => s.Id == _inicioVisible) ?? _viewModel.Solicitudes.FirstOrDefault();
        if (fila is not null)
            Listado.ScrollTo(fila, position: ScrollToPosition.Start, animate: false);
    }

    private void Listado_Scrolled(object? sender, ItemsViewScrolledEventArgs e)
    {
        if (e.FirstVisibleItemIndex >= 0 && e.FirstVisibleItemIndex < _viewModel.Solicitudes.Count)
            _inicioVisible = _viewModel.Solicitudes[e.FirstVisibleItemIndex].Id;
    }

    private Task MostrarAccionesAsync(SolicitudGestion fila, VisualElement origen, ContentView tarjeta) =>
        EjecutarAsync(() =>
        {
            if (Navigation.ModalStack.Count > 0)
                return Task.CompletedTask;
            var acciones = new List<AccionPanelVisual>();
            if (!fila.ProtegidaPorHistorial)
                acciones.Add(new("Editar solicitud", "editar", _viewModel.EditarCommand, fila));
            acciones.Add(new("Ver equipos asociados", "equipo", _viewModel.VerResiduosCommand, fila));
            if (!fila.ProtegidaPorHistorial)
                acciones.Add(new("Eliminar solicitud", "eliminar", _viewModel.EliminarCommand, fila, Destructiva: true));
            return Navigation.PushModalAsync(new PanelAccionesVisual
            {
                Title = $"Acciones · {fila.CodigoSolicitud}",
                Descripcion = fila.ProtegidaPorHistorial
                    ? $"{fila.EstadoGestion}. La edición y eliminación están bloqueadas por su historial de jornada; puedes consultar los equipos asociados."
                    : fila.EstadoGestion,
                Acciones = acciones,
                RestaurarFoco = () => Dispatcher.Dispatch(() =>
                {
                    if (ReferenceEquals(tarjeta.BindingContext, fila) && origen.Handler is not null)
                        origen.Focus();
                })
            }, animated: false);
        });

    private sealed class FilaGestion(SolicitudesPage pagina) : ContentView
    {
        protected override void OnBindingContextChanged()
        {
            base.OnBindingContextChanged();
            Content = BindingContext is SolicitudGestion fila
                ? TarjetaSolicitudVisual.Gestion(fila,
                    () => pagina.EjecutarAsync(() => pagina.Navigation.PushModalAsync(new ConsultaCiudadanaPage(fila.Id))),
                    origen => pagina.MostrarAccionesAsync(fila, origen, this))
                : null;
        }
    }

    private async Task EjecutarAsync(Func<Task> accion)
    {
        if (_ocupada)
            return;
        _ocupada = true;
        try { await OperacionBaseDatos.EjecutarAsync(accion); }
        finally { _ocupada = false; }
    }
}
