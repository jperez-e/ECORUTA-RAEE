using CommunityToolkit.Mvvm.Input;
using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.ViewModels;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

public partial class JornadaDetallePage : ContentPage, IQueryAttributable
{
    private readonly JornadaRecoleccionViewModel _viewModel = new();
    private readonly AsyncRelayCommand<SolicitudRecoleccion> _consultar;
    private bool _abriendo;

    public JornadaDetallePage()
    {
        InitializeComponent();
        BindingContext = _viewModel;
        _consultar = new AsyncRelayCommand<SolicitudRecoleccion>(solicitud => solicitud is null
            ? Task.CompletedTask : AbrirAsync(new ConsultaCiudadanaPage(solicitud.Id)));
        _viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(JornadaRecoleccionViewModel.Ocupado) && !_viewModel.Ocupado)
                ActualizarSecuencia();
        };
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        query.TryGetValue("Zona", out var zona);
        query.TryGetValue("MunicipioId", out var municipio);
        query.TryGetValue("JornadaId", out var id);
        if (zona is string || municipio is string || id is int)
            _viewModel.Preparar(zona as string, id as int?, municipio as string);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.CargarPantallaAsync();
    }

    private void ActualizarSecuencia()
    {
        if (_viewModel.EsVistaPreviaMunicipal || _viewModel.ErrorCarga)
            return;
        var paradas = _viewModel.Paradas;
        bool ordenVigente = _viewModel.MetodoVigente is not null;
        var filas = paradas.Select((parada, indice) =>
        {
            var s = parada.Solicitud;
            string? nota = parada.DistanciaKm is double km ? $"{km:0.###} km en línea recta desde la parada anterior"
                : s.UbicacionPendiente ? "Ubicación pendiente" : null;
            if (_viewModel.TieneDetalle)
                nota = string.Join(" · ", new[] { nota,
                    string.IsNullOrWhiteSpace(s.TelefonoContacto) ? "Sin teléfono registrado" : "Teléfono disponible" }
                    .Where(t => !string.IsNullOrEmpty(t)));
            return new ItemParadaVisual(ordenVigente && parada.Orden > 0 ? parada.Orden : null, s.CodigoSolicitud,
                JornadasVisuales.DetalleParada(s, _viewModel.UnidadesDe(s.Id), nota), _consultar, s, "Ver detalles",
                _viewModel.PuedePlanificar ? _viewModel.EditarSolicitudCommand : null, "Editar solicitud",
                ConectarSiguiente: ordenVigente && indice + 1 < paradas.Count);
        }).ToArray();
        if (filas.Length == 0)
        {
            Secuencia.Header = null;
            Secuencia.EmptyView = CrearCabecera(sinParadas: true);
        }
        else
        {
            Secuencia.EmptyView = null;
            Secuencia.Header = CrearCabecera(sinParadas: false);
        }
        Secuencia.ItemsSource = filas;
    }

    private View CrearCabecera(bool sinParadas)
    {
        var contenido = new VerticalStackLayout { Spacing = EspacioGrupo, Margin = new Thickness(0, 0, 0, 8) };
        if (_viewModel.Jornada is { } jornada)
        {
            bool cancelada = jornada.Estado == JornadaRecoleccion.Cancelada;
            var orden = _viewModel.MetodoVigente is not null ? EstadoOrdenCampo.Vigente
                : jornada.RutaDesactualizada ? EstadoOrdenCampo.Desactualizado : EstadoOrdenCampo.Pendiente;
            contenido.Add(Tarjeta(
                DisenoVisual.Fila(new BloqueFechaVisual { Fecha = jornada.FechaProgramada },
                    new FilaInformacionVisual { Titulo = jornada.ZonaVisible, Descripcion = jornada.TipoAgrupacion, Icono = "camion" }),
                new EtiquetaEstadoVisual { Estado = cancelada ? EstadoOperativoVisual.Cancelada : EstadoOperativoVisual.Programada },
                JornadasVisuales.Resumen(jornada.CantidadSolicitudes, _viewModel.UnidadesJornada, jornada.PesoTotal),
                Texto($"Creada el {jornada.FechaCreacion:dd/MM/yyyy}", "VisualCaption")));
            var plan = new List<View>
            {
                new EncabezadoSeccionVisual { Titulo = "Planificación del recorrido" },
                JornadasVisuales.Orden(orden, _viewModel.MetodoVigente, cancelada),
                Texto(cancelada ? "Jornada cancelada. Consulta del historial." : _viewModel.EstadoRuta)
            };
            if (_viewModel.DistanciaRecta is double distancia)
                plan.Add(Texto($"{distancia:0.##} km en línea recta en total", "VisualLabelStrong"));
            if (_viewModel.CoordenadasIncompletas > 0)
                plan.Add(new MensajeVisual { Titulo = $"Ubicaciones pendientes · {_viewModel.CoordenadasIncompletas}", Tono = TonoVisual.Ambar });
            plan.Add(Boton("Ver mapa", () => AbrirAsync(new MapaJornadaPage(jornada.Id))));
            if (_viewModel.PuedeCancelar)
            {
                var acciones = new Button { Text = "Acciones de la jornada", Style = Estilo("AccionVisual"), ImageSource = "ui_mas.png" };
                acciones.Clicked += async (_, _) => await AbrirAccionesAsync(jornada, acciones);
                plan.Add(acciones);
            }
            contenido.Add(Tarjeta(plan.ToArray()));
        }
        else if (_viewModel.EsVistaPrevia && _viewModel.Disponibilidad is { } grupo)
        {
            contenido.Add(Tarjeta(new EncabezadoSeccionVisual { Titulo = "Resumen de la jornada histórica", Descripcion = grupo.EstadoUmbral },
                JornadasVisuales.Resumen(grupo.Cantidad, _viewModel.UnidadesSeleccionadas, grupo.Peso, "Solicitudes elegibles"),
                new MedidorUmbralesVisual { Cantidad = grupo.Cantidad, MetaCantidad = grupo.Umbrales.Cantidad,
                    Peso = grupo.Peso, MetaPeso = grupo.Umbrales.Peso }));
        }
        if (sinParadas && (_viewModel.TieneDetalle || _viewModel.EsVistaPrevia))
            contenido.Add(new MensajeVisual { Titulo = "Sin solicitudes para mostrar", Icono = "panel" });
        else if (!sinParadas)
            contenido.Add(new EncabezadoSeccionVisual { Titulo = _viewModel.ListaParadasTitulo });
        return contenido;
    }

    private Task AbrirAccionesAsync(JornadaRecoleccion jornada, VisualElement origen)
    {
        var acciones = new List<AccionPanelVisual>();
        if (_viewModel.PuedePlanificar)
            acciones.Add(new(_viewModel.AccionRuta, "ruta", _viewModel.PlanificarRutaCommand));
        acciones.Add(new("Cancelar jornada", "cancelada", _viewModel.CancelarJornadaCommand, Destructiva: true));
        return AbrirAsync(new PanelAccionesVisual
        {
            Title = "Acciones de la jornada", Descripcion = jornada.ZonaVisible, Acciones = acciones,
            RestaurarFoco = () => Dispatcher.Dispatch(() =>
            {
                if (origen.Handler is not null)
                    origen.Focus();
            })
        }, animada: false);
    }

    private async Task AbrirAsync(Page pagina, bool animada = true)
    {
        if (_abriendo || !_viewModel.PuedeInteractuar || Navigation.ModalStack.Count > 0)
            return;
        _abriendo = true;
        try { await Navigation.PushModalAsync(pagina, animada); }
        finally { _abriendo = false; }
    }
}
