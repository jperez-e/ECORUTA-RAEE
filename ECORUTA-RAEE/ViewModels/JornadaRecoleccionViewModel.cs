using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;
using ECORUTA_RAEE.Views;

namespace ECORUTA_RAEE.ViewModels;

internal partial class JornadaRecoleccionViewModel : ObservableObject
{
    private string? _zona;
    private string? _municipioId;
    private int? _jornadaId;
    private bool _seleccionIniciada;
    private bool _seleccionEnLote;
    private int _consultaRecolectores;
    private IReadOnlyDictionary<int, long> _unidades = new Dictionary<int, long>();
    private TaskCompletionSource? _operacionEnCurso;

    [ObservableProperty] private ZonaDisponible? disponibilidadTotal;
    [ObservableProperty] private long unidadesSeleccionadas;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(PuedeInteractuar), nameof(PuedeCrear), nameof(MostrarParadas),
        nameof(MostrarPreparacion), nameof(MostrarCandidatas))]
    private bool errorCarga;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EsVistaPreviaMunicipal), nameof(MostrarParadas), nameof(PuedeCrear),
        nameof(MostrarPreparacion), nameof(MostrarCandidatas))]
    private bool esVistaPrevia;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeCrear), nameof(DispersionVisible))]
    private ZonaDisponible? disponibilidad;

    [ObservableProperty] private IReadOnlyList<CandidataJornada> candidatas = [];
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DispersionVisible))]
    private double dispersionKm;
    [ObservableProperty] private string referenciaDistancia = "";
    [ObservableProperty] private string avisoDistancia = "";

    public bool EsVistaPreviaMunicipal => EsVistaPrevia && _municipioId is not null;
    public bool MostrarParadas => !EsVistaPreviaMunicipal && !ErrorCarga;
    public bool MostrarPreparacion => EsVistaPrevia && !ErrorCarga;
    public bool MostrarCandidatas => EsVistaPreviaMunicipal && !ErrorCarga;
    public bool PuedeCrear => PuedeInteractuar && EsVistaPrevia && Disponibilidad?.AlcanzaUmbral == true &&
        Recolector is not null && Recolectores.Contains(Recolector);
    [ObservableProperty, NotifyPropertyChangedFor(nameof(PuedeCrear), nameof(HayRecolectores), nameof(AvisoRecolectores))]
    private IReadOnlyList<RecolectorDisponible> recolectores = [];
    [ObservableProperty, NotifyPropertyChangedFor(nameof(PuedeCrear), nameof(ResponsableVisible))]
    private RecolectorDisponible? recolector;
    public bool HayRecolectores => Recolectores.Count > 0;
    public string AvisoRecolectores => HayRecolectores
        ? "Elige un recolector activo para la fecha seleccionada."
        : "Sin recolectores disponibles. Revisa las cuentas activas o actualiza esta pantalla.";
    public string ResponsableVisible => Recolector?.Etiqueta ?? "Ningún recolector seleccionado";
    public string DispersionVisible => Disponibilidad is { Cantidad: > 1 }
        ? $"{DispersionKm:0.##} km en línea recta"
        : "Selecciona al menos dos solicitudes para medir la separación.";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeCancelar), nameof(TieneDetalle), nameof(PuedePlanificar))]
    private JornadaRecoleccion? jornada;

    private IReadOnlyList<SolicitudRecoleccion> _solicitudes = Array.Empty<SolicitudRecoleccion>();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ListaParadasTitulo))]
    private IReadOnlyList<ParadaRuta> paradas = Array.Empty<ParadaRuta>();

    [ObservableProperty]
    private string estadoRuta = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayCoordenadasIncompletas))]
    private int coordenadasIncompletas;

    [ObservableProperty]
    private string accionRuta = "Generar orden sugerido";

    [ObservableProperty, NotifyPropertyChangedFor(nameof(UnidadesJornadaVisibles))] private long unidadesJornada;
    public string UnidadesJornadaVisibles => ParadaCampo.UnidadesVisibles(UnidadesJornada);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TieneDistancia))]
    private double? distanciaRecta;

    public bool TieneDistancia => DistanciaRecta.HasValue;

    [ObservableProperty]
    private DateTime fechaProgramada = DateTime.Today;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayMensaje))]
    private string mensaje = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeInteractuar), nameof(PuedeCrear))]
    private bool ocupado;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayConfirmacion))]
    private string confirmacion = string.Empty;

    public bool PuedeCancelar => Jornada?.Estado == JornadaRecoleccion.Programada;
    public bool TieneDetalle => Jornada is not null;
    public bool PuedePlanificar => PuedeCancelar && Jornada!.CantidadSolicitudes > 0;
    public bool HayCoordenadasIncompletas => CoordenadasIncompletas > 0;
    public bool HayConfirmacion => Confirmacion.Length > 0;
    public bool HayMensaje => Mensaje.Length > 0;
    public bool PuedeInteractuar => !Ocupado && !ErrorCarga;
    public string ListaParadasTitulo => MetodoVigente == MetodoRuta.Antiguedad ? "Paradas por antigüedad"
        : Paradas.Count > 0 && Paradas[0].Orden > 0 ? "Paradas en orden sugerido" : "Solicitudes de la jornada";

    async partial void OnFechaProgramadaChanged(DateTime value)
    {
        Mensaje = string.Empty;
        if (EsVistaPrevia && !await OperacionBaseDatos.EjecutarAsync(CargarRecolectoresAsync) && FechaProgramada == value)
            Mensaje = "No se pudo consultar la disponibilidad de recolectores.";
    }

    private async Task CargarRecolectoresAsync()
    {
        int consulta = ++_consultaRecolectores;
        int? elegido = Recolector?.Id;
        Recolectores = [];
        var opciones = await JornadaService.Instancia.RecolectoresDisponiblesAsync(FechaProgramada);
        if (consulta != _consultaRecolectores)
            return;
        Recolector = opciones.FirstOrDefault(r => r.Id == elegido);
        Recolectores = opciones;
    }

    public void Preparar(string? zona, int? id, string? municipioId = null)
    {
        if (_municipioId != municipioId || _zona != zona || _jornadaId != id)
        {
            _seleccionIniciada = false;
            Recolector = null;
            Recolectores = [];
            _consultaRecolectores++;
        }
        _zona = zona;
        _jornadaId = id;
        _municipioId = municipioId;
    }

    public Task CargarPantallaAsync() => EjecutarAsync(CargarAsync);

    [RelayCommand]
    private Task Reintentar() => CargarPantallaAsync();

    private async Task CargarAsync()
    {
        Mensaje = string.Empty;
        Confirmacion = string.Empty;
        if (_jornadaId is int id)
        {
            MostrarDetalle(await JornadaService.Instancia.ObtenerDetalleAsync(id, incluirRutaCancelada: true, incluirUnidades: true));
            if (Jornada is null)
                Mensaje = "La jornada ya no está disponible.";
        }
        else if (_municipioId is not null)
        {
            var vista = await JornadaService.Instancia.ObtenerVistaMunicipalAsync(_municipioId);
            if (vista is null)
            {
                EsVistaPrevia = false;
                Mensaje = "El municipio no está disponible. Selecciona otro territorio.";
                return;
            }
            var anteriores = Candidatas.Where(c => c.Seleccionada).Select(c => c.Solicitud.Id).ToHashSet();
            _unidades = vista.Unidades;
            Candidatas = vista.Solicitudes.Select(s => new CandidataJornada(s, UnidadesDe(s.Id),
                !_seleccionIniciada || anteriores.Contains(s.Id), ActualizarSeleccion)).ToArray();
            _seleccionIniciada = true;
            DisponibilidadTotal = Disponibilidad = vista.Disponibilidad;
            EsVistaPrevia = true;
            ActualizarSeleccion();
        }
        else if (_zona is not null)
        {
            var vista = await JornadaService.Instancia.ObtenerVistaPreviaAsync(_zona);
            DisponibilidadTotal = Disponibilidad = vista.Disponibilidad;
            _solicitudes = vista.Solicitudes;
            _unidades = vista.Unidades;
            UnidadesSeleccionadas = _solicitudes.Sum(s => UnidadesDe(s.Id));
            Paradas = FilasSinPlan();
            EsVistaPrevia = true;
        }
        if (EsVistaPrevia)
            await CargarRecolectoresAsync();
    }

    [RelayCommand]
    private Task CrearJornada() => EjecutarAsync(async () =>
    {
        if (Disponibilidad is not { AlcanzaUmbral: true } disponibilidadActual || !EsVistaPrevia ||
            Recolector is not { } responsable || !Recolectores.Contains(responsable))
            return;

        if (FechaProgramada.Date < DateTime.Today)
        {
            Mensaje = "Selecciona la fecha de hoy o una posterior.";
            return;
        }

        var ids = (_municipioId is null ? _solicitudes : Seleccionadas()).Select(s => s.Id).ToArray();
        var fecha = FechaProgramada;
        var resumen = new ResumenProgramacion(UnidadesSeleccionadas, disponibilidadActual.Peso, disponibilidadActual.Umbrales);
        bool confirmada = await Shell.Current.DisplayAlertAsync(
            "Confirmar jornada",
            $"{disponibilidadActual.ZonaVisible} · {fecha:dd/MM/yyyy}\nRecolector responsable: {responsable.Nombre}\n\n" +
            $"{PresentacionTexto.Cantidad(ids.Length, "solicitud", "solicitudes")} · {ParadaCampo.UnidadesVisibles(UnidadesSeleccionadas)} · " +
            $"{disponibilidadActual.Peso:0.##} kg estimados\n{disponibilidadActual.EstadoUmbral}." +
            (responsable.Jornadas > 0 ? $"\n\n{responsable.Etiqueta} para la misma fecha. Confirma si deseas continuar." : ""),
            "Confirmar y programar", "Revisar");
        if (!confirmada)
            return;

        var creada = _municipioId is { } municipio
            ? await JornadaService.Instancia.CrearMunicipalAsync(municipio, fecha, ids, responsable.Id, responsable.Jornadas, resumen)
            : await JornadaService.Instancia.CrearAsync(_zona!, fecha, ids, responsable.Id, responsable.Jornadas, resumen);
        if (creada is null)
        {
            await CargarAsync();
            Mensaje = "Cambió la disponibilidad, el recolector o los umbrales. Revisa los datos actualizados.";
            return;
        }

        _jornadaId = creada.Id;
        await CargarAsync();
        Confirmacion = "Jornada programada.";
    });

    [RelayCommand]
    private async Task PlanificarRuta()
    {
        // Al cerrar PanelAccionesVisual, OnAppearing puede iniciar una recarga
        // justo antes de que el panel invoque este comando. Esperamos esa carga
        // para no descartar la acciÃ³n por Ocupado.
        while (Ocupado && _operacionEnCurso is { } operacion)
            await operacion.Task;

        await EjecutarAsync(async () =>
        {
            if (Jornada is not { Estado: JornadaRecoleccion.Programada } jornada)
                return;

            var actualizada = await JornadaService.Instancia.GenerarRutaAsync(jornada.Id);
            if (actualizada is null)
            {
                await CargarAsync();
                Mensaje = "La jornada ya no tiene solicitudes disponibles para planificar.";
                return;
            }

            Mensaje = string.Empty;
            await CargarAsync();
            Confirmacion = "Orden sugerido guardado.";
        });
    }

    [RelayCommand]
    private async Task EditarSolicitud(SolicitudRecoleccion? solicitud)
    {
        if (solicitud is null || !PuedePlanificar || Ocupado)
            return;

        await Shell.Current.GoToAsync(nameof(SolicitudFormPage), new ShellNavigationQueryParameters
        {
            ["SolicitudId"] = solicitud.Id,
            ["VolverAJornada"] = true
        });
    }

    [RelayCommand]
    private Task CancelarJornada() => EjecutarAsync(async () =>
    {
        if (Jornada is not { Estado: JornadaRecoleccion.Programada } jornada)
            return;

        bool confirmar = await Shell.Current.DisplayAlertAsync(
            "Cancelar jornada", "Se conservará la jornada en el historial. Sus solicitudes se liberarán y podrán participar en otra jornada cuando cumplan los criterios.",
            "Cancelar jornada", "Volver");
        if (!confirmar)
            return;

        bool cancelada = await JornadaService.Instancia.CancelarAsync(jornada.Id);
        await CargarAsync();
        if (!cancelada)
            Mensaje = "La jornada ya no está activa.";
        else
            Confirmacion = "Jornada cancelada. Sus solicitudes pendientes vuelven a estar disponibles.";
    });

    private async Task EjecutarAsync(Func<Task> operacion)
    {
        if (Ocupado)
            return;

        var finalizacion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _operacionEnCurso = finalizacion;
        Ocupado = true;
        Confirmacion = string.Empty;
        try
        {
            ErrorCarga = !await OperacionBaseDatos.EjecutarAsync(operacion);
            if (ErrorCarga)
                Mensaje = "No se pudieron actualizar los datos de la jornada. Reintenta antes de continuar.";
        }
        finally
        {
            Ocupado = false;
            if (ReferenceEquals(_operacionEnCurso, finalizacion))
                _operacionEnCurso = null;
            finalizacion.TrySetResult();
        }
    }

    private void MostrarDetalle(JornadaRecoleccion? detalle)
    {
        UnidadesJornada = detalle?.UnidadesEquipos ?? 0;
        Jornada = detalle;
        _solicitudes = detalle?.Solicitudes ?? Array.Empty<SolicitudRecoleccion>();
        _unidades = detalle?.UnidadesPorSolicitud ?? new Dictionary<int, long>();
        var ruta = detalle?.Ruta;
        Paradas = ruta?.Paradas ?? FilasSinPlan();
        DistanciaRecta = ruta is { Metodo: MetodoRuta.VecinoMasCercano } && ruta.Paradas.Any(p => p.TieneDistancia)
            ? ruta.Paradas.Sum(p => p.DistanciaKm ?? 0) : null;
        CoordenadasIncompletas = _solicitudes.Count(s => !Coordenadas.SonValidas(s));
        EstadoRuta = ruta?.Metodo switch
        {
            MetodoRuta.VecinoMasCercano => "Orden vigente por proximidad geográfica. Las distancias son en línea recta.",
            MetodoRuta.Antiguedad => "Orden vigente por antigüedad. No hay distancias estimadas.",
            _ => detalle?.RutaDesactualizada == true
                ? "Los datos de las paradas cambiaron. Regenera el orden sugerido."
                : "Todavía no hay un orden de paradas."
        };
        AccionRuta = ruta is not null || detalle?.RutaDesactualizada == true
            ? "Regenerar orden sugerido"
            : "Generar orden sugerido";
        EsVistaPrevia = false;
    }

    private IReadOnlyList<ParadaRuta> FilasSinPlan() =>
        _solicitudes.Select(s => new ParadaRuta(s, 0, null)).ToList();

    private IReadOnlyList<SolicitudRecoleccion> Seleccionadas() =>
        Candidatas.Where(c => c.Seleccionada).Select(c => c.Solicitud).ToArray();

    internal long UnidadesDe(int solicitudId) => _unidades.GetValueOrDefault(solicitudId);
    internal MetodoRuta? MetodoVigente => Jornada?.Ruta?.Metodo;

    [RelayCommand]
    private void CambiarSeleccionCompleta(bool marcada)
    {
        if (!EsVistaPreviaMunicipal || Ocupado || !Candidatas.Any(c => c.Seleccionada != marcada))
            return;
        _seleccionEnLote = true;
        try
        {
            foreach (var candidata in Candidatas)
                candidata.Seleccionada = marcada;
        }
        finally { _seleccionEnLote = false; }
        ActualizarSeleccion();
    }

    private void ActualizarSeleccion()
    {
        if (_seleccionEnLote || Disponibilidad is not { } datos)
            return;
        var seleccionadas = Seleccionadas();
        Disponibilidad = datos with { Cantidad = seleccionadas.Count, Peso = seleccionadas.Sum(s => s.PesoTotalEstimado) };
        UnidadesSeleccionadas = seleccionadas.Sum(s => UnidadesDe(s.Id));
        DispersionKm = PlanificadorRutas.DispersionMaximaKm(seleccionadas);
        ActualizarAvisoDistancia();
    }

    partial void OnReferenciaDistanciaChanged(string value) => ActualizarAvisoDistancia();

    private void ActualizarAvisoDistancia()
    {
        string normalizado = (ReferenciaDistancia ?? "").Trim().Replace(',', '.');
        if (Disponibilidad is not { Cantidad: > 1 })
            AvisoDistancia = "Selecciona al menos dos puntos para evaluar la dispersión.";
        else if (normalizado.Length == 0)
            AvisoDistancia = "Revisa los puntos más separados antes de programar.";
        else if (!double.TryParse(normalizado, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double referencia)
            || !double.IsFinite(referencia) || referencia <= 0)
            AvisoDistancia = "Introduce una referencia de distancia mayor que cero.";
        else
            AvisoDistancia = DispersionKm > referencia
                ? "La separación supera tu referencia. Revisa los puntos o ajusta la selección."
                : "La separación está dentro de tu referencia de revisión.";
    }
}

internal sealed partial class CandidataJornada : ObservableObject
{
    private readonly Action _alCambiar;
    public SolicitudRecoleccion Solicitud { get; }
    public long Unidades { get; }
    public string Medidas => $"{ParadaCampo.UnidadesVisibles(Unidades)} · {Solicitud.PesoTotalEstimado:0.##} kg estimados";

    [ObservableProperty] private bool seleccionada;

    internal CandidataJornada(SolicitudRecoleccion solicitud, long unidades, bool seleccion, Action alCambiar) =>
        (Solicitud, Unidades, seleccionada, _alCambiar) = (solicitud, unidades, seleccion, alCambiar);

    partial void OnSeleccionadaChanged(bool value) => _alCambiar();
}
