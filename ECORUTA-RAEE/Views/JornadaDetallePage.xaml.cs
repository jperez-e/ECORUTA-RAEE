using CommunityToolkit.Mvvm.Input;
using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;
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
        ProgramacionMunicipal.Content = CrearProgramacion();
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
            if (_viewModel.Jornada?.Resultados.GetValueOrDefault(s.Id) is { } resultado)
                nota = $"{resultado.Estado} · {resultado.FechaLocal:g}" +
                    (resultado.Recogida ? "" : $"\n{resultado.Motivo}\n{resultado.Observaciones}");
            else if (_viewModel.Jornada?.Estado == JornadaRecoleccion.EnCurso)
                nota = "En recolección" + (string.IsNullOrWhiteSpace(nota) ? "" : $" · {nota}");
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
                JornadasVisuales.EstadoJornada(jornada.Estado),
                JornadasVisuales.Resumen(jornada.CantidadSolicitudes, _viewModel.UnidadesJornada, jornada.PesoTotal),
                new FilaInformacionVisual { Titulo = jornada.Responsable?.Recolector ??
                    (cancelada ? "Sin responsable registrado" : "Pendiente de asignación"), Descripcion = "Recolector responsable", Icono = "persona" },
                Texto($"Creada el {jornada.FechaCreacion:dd/MM/yyyy}", "VisualCaption")));
            if (jornada.Progreso is { } progreso)
            {
                contenido.Add(JornadasVisuales.Progreso(jornada.CantidadSolicitudes, progreso.Recogidas, progreso.Incidencias,
                    progreso.InicioUtc, progreso.FinUtc));
                contenido.Add(Boton("Historial operativo", () => AbrirHistorialOperativoAsync(jornada, progreso)));
            }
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
            contenido.Add(Tarjeta(
                !_viewModel.PuedeCancelar ? Texto(cancelada ? "Jornada histórica" : "Responsable de la ejecución", "VisualCaption") :
                    Boton(jornada.Responsable is null ? "Asignar recolector" : "Reasignar recolector", () => AbrirAsignacionAsync(jornada)),
                Boton("Historial de responsables", () => AbrirHistorialAsync(jornada))));
        }
        else if (_viewModel.EsVistaPrevia && _viewModel.Disponibilidad is { } grupo)
        {
            contenido.Add(Tarjeta(new EncabezadoSeccionVisual { Titulo = "Resumen de la jornada histórica", Descripcion = grupo.EstadoUmbral },
                JornadasVisuales.Resumen(grupo.Cantidad, _viewModel.UnidadesSeleccionadas, grupo.Peso, "Solicitudes elegibles"),
                new MedidorUmbralesVisual { Cantidad = grupo.Cantidad, MetaCantidad = grupo.Umbrales.Cantidad,
                    Peso = grupo.Peso, MetaPeso = grupo.Umbrales.Peso }));
            contenido.Add(CrearProgramacion());
        }
        if (sinParadas && (_viewModel.TieneDetalle || _viewModel.EsVistaPrevia))
            contenido.Add(new MensajeVisual { Titulo = "Sin solicitudes para mostrar", Icono = "panel" });
        else if (!sinParadas)
            contenido.Add(new EncabezadoSeccionVisual { Titulo = _viewModel.ListaParadasTitulo });
        return contenido;
    }

    private Task AbrirHistorialOperativoAsync(JornadaRecoleccion jornada, ProgresoJornada progreso)
    {
        const string titulo = "Historial operativo";
        var pagina = new ContentPage { Title = titulo, Style = Estilo("CanvasVisual") };
        var lista = new VerticalStackLayout { Padding = MargenPantalla, Spacing = EspacioGrupo,
            Children = { new EncabezadoSecundario(titulo, () => pagina.Navigation.PopModalAsync()),
                JornadasVisuales.Encabezado("Actividad de la jornada", jornada.ZonaVisible) } };
        lista.Add(Tarjeta(Texto("Inicio", "VisualLabelStrong"), Texto($"{progreso.InicioLocal:g} · {jornada.Responsable?.Recolector}")));
        var codigos = jornada.Solicitudes.ToDictionary(s => s.Id, s => s.CodigoSolicitud);
        foreach (var resultado in jornada.Resultados.Values.OrderBy(r => r.FechaUtc).ThenBy(r => r.SolicitudId))
        {
            lista.Add(Tarjeta(Texto(codigos.GetValueOrDefault(resultado.SolicitudId, "Parada"), "VisualLabelStrong"),
                JornadasVisuales.Resultado(resultado.Estado, resultado, mostrarMotivo: true)));
        }
        if (progreso.FinLocal is DateTime fin)
            lista.Add(Tarjeta(Texto("Finalización", "VisualLabelStrong"), Texto($"{fin:g} · {jornada.Responsable?.Recolector}")));
        pagina.Content = JornadasVisuales.Fondo(new ScrollView { Content = lista });
        return AbrirAsync(pagina);
    }

    private View CrearProgramacion()
    {
        var fecha = new DatePicker { Format = "dd/MM/yyyy" };
        fecha.SetBinding(DatePicker.DateProperty, new Binding(nameof(_viewModel.FechaProgramada), BindingMode.TwoWay, source: _viewModel));
        fecha.SetBinding(IsEnabledProperty, new Binding(nameof(_viewModel.PuedeInteractuar), source: _viewModel));
        SemanticProperties.SetDescription(fecha, "Fecha de recogida");
        var elegido = Texto("", "VisualLabelStrong");
        elegido.SetBinding(Label.TextProperty, new Binding(nameof(_viewModel.ResponsableVisible), source: _viewModel));
        var aviso = Texto("");
        aviso.SetBinding(Label.TextProperty, new Binding(nameof(_viewModel.AvisoRecolectores), source: _viewModel));
        var selector = Boton("Elegir recolector", () => AbrirAsync(new SelectorRecolectorPage(_viewModel.Recolectores,
            r => _viewModel.Recolector = r, seleccion: _viewModel.Recolector)));
        selector.SetBinding(IsEnabledProperty, new Binding(nameof(_viewModel.HayRecolectores), source: _viewModel));
        return Tarjeta(new EncabezadoSeccionVisual { Titulo = "Programación" },
            Texto("Fecha de recogida", "FieldLabel"), new MarcoCampo { Content = fecha },
            new EncabezadoSeccionVisual { Titulo = "Recolector responsable" }, elegido, aviso, selector,
            Boton("Gestionar recolectores", () => AbrirAsync(new RecolectoresPage(modal: true))));
    }

    private async Task AbrirAsignacionAsync(JornadaRecoleccion jornada)
    {
        IReadOnlyList<RecolectorDisponible> opciones = [];
        if (await OperacionBaseDatos.EjecutarAsync(async () =>
            opciones = await JornadaService.Instancia.RecolectoresDisponiblesAsync(jornada.FechaProgramada)))
            await AbrirAsync(new SelectorRecolectorPage(opciones, jornada: jornada));
    }

    private async Task AbrirHistorialAsync(JornadaRecoleccion jornada)
    {
        IReadOnlyList<HistorialRecolector> historial = [];
        if (!await OperacionBaseDatos.EjecutarAsync(async () =>
            historial = await JornadaService.Instancia.HistorialRecolectoresAsync(jornada.Id)))
            return;
        const string titulo = "Historial de responsables";
        var pagina = new ContentPage { Title = titulo, Style = Estilo("CanvasVisual") };
        var lista = new VerticalStackLayout { Padding = MargenPantalla, Spacing = EspacioGrupo,
            Children = { new EncabezadoSecundario(titulo, () => pagina.Navigation.PopModalAsync()),
                JornadasVisuales.Encabezado("Cambios de responsable", jornada.ZonaVisible) } };
        if (historial.Count == 0)
            lista.Add(Texto("Todavía no hay asignaciones registradas."));
        foreach (var cambio in historial)
        {
            var fecha = new DateTime(cambio.FechaUtc, DateTimeKind.Utc).ToLocalTime();
            lista.Add(Tarjeta(Texto(cambio.Anterior is null ? cambio.Recolector : $"{cambio.Anterior} → {cambio.Recolector}",
                    "VisualLabelStrong"),
                Texto($"{fecha:g} · Gestor: {cambio.Gestor}"), Texto(cambio.Motivo ?? "Asignación inicial")));
        }
        pagina.Content = JornadasVisuales.Fondo(new ScrollView { Content = lista });
        await AbrirAsync(pagina);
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
