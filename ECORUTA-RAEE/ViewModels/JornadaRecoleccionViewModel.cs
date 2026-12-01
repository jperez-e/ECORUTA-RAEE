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

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EsVistaPreviaMunicipal), nameof(MostrarParadas), nameof(PuedeCrear))]
    private bool esVistaPrevia;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PuedeCrear))]
    private ZonaDisponible? disponibilidad;

    [ObservableProperty] private IReadOnlyList<CandidataJornada> candidatas = [];
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DispersionVisible))]
    private double dispersionKm;
    [ObservableProperty] private string referenciaDistancia = "";
    [ObservableProperty] private string avisoDistancia = "";

    public bool EsVistaPreviaMunicipal => EsVistaPrevia && _municipioId is not null;
    public bool MostrarParadas => !EsVistaPreviaMunicipal;
    public bool PuedeCrear => !Ocupado && EsVistaPrevia && Disponibilidad?.AlcanzaUmbral == true;
    public string DispersionVisible => $"Mayor separación entre dos puntos · {DispersionKm:0.##} km en línea recta";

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
    public bool PuedeInteractuar => !Ocupado;
    public string ListaParadasTitulo => Paradas.Count > 0 && Paradas[0].Orden > 0
        ? "Paradas en orden sugerido" : "Solicitudes de la jornada";

    partial void OnFechaProgramadaChanged(DateTime value) => Mensaje = string.Empty;

    public void Preparar(string? zona, int? id, string? municipioId = null)
    {
        if (_municipioId != municipioId || _zona != zona || _jornadaId != id)
            _seleccionIniciada = false;
        _zona = zona;
        _jornadaId = id;
        _municipioId = municipioId;
    }

    public Task CargarPantallaAsync() => EjecutarAsync(CargarAsync);

    private async Task CargarAsync()
    {
        Mensaje = string.Empty;
        Confirmacion = string.Empty;
        if (_jornadaId is int id)
        {
            MostrarDetalle(await JornadaService.Instancia.ObtenerDetalleAsync(id, incluirUnidades: true));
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
            Candidatas = vista.Solicitudes.Select(s => new CandidataJornada(s,
                !_seleccionIniciada || anteriores.Contains(s.Id), ActualizarSeleccion)).ToArray();
            _seleccionIniciada = true;
            Disponibilidad = vista.Disponibilidad;
            EsVistaPrevia = true;
            ActualizarSeleccion();
        }
        else if (_zona is not null)
        {
            var vista = await JornadaService.Instancia.ObtenerVistaPreviaAsync(_zona);
            Disponibilidad = vista.Disponibilidad;
            _solicitudes = vista.Solicitudes;
            Paradas = FilasSinPlan();
            EsVistaPrevia = true;
        }
    }

    [RelayCommand]
    private Task CrearJornada() => EjecutarAsync(async () =>
    {
        if (Disponibilidad is not { AlcanzaUmbral: true } disponibilidadActual || !EsVistaPrevia)
            return;

        if (FechaProgramada.Date < DateTime.Today)
        {
            Mensaje = "Selecciona la fecha de hoy o una posterior.";
            return;
        }

        var ids = (_municipioId is null ? _solicitudes : Seleccionadas()).Select(s => s.Id).ToArray();
        var fecha = FechaProgramada;
        bool confirmada = await Shell.Current.DisplayAlertAsync(
            "Confirmar jornada",
            $"Solicitudes que se asignarán: {ids.Length}. {disponibilidadActual.ZonaVisible}, {fecha:dd/MM/yyyy}.",
            "Programar jornada", "Revisar");
        if (!confirmada)
            return;

        var creada = _municipioId is { } municipio
            ? await JornadaService.Instancia.CrearMunicipalAsync(municipio, fecha, ids)
            : await JornadaService.Instancia.CrearAsync(_zona!, fecha, ids);
        if (creada is null)
        {
            await CargarAsync();
            Mensaje = "La disponibilidad o los umbrales cambiaron. Revisa las solicitudes actualizadas.";
            return;
        }

        _jornadaId = creada.Id;
        await CargarAsync();
        Confirmacion = "Jornada programada.";
    });

    [RelayCommand]
    private Task PlanificarRuta() => EjecutarAsync(async () =>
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

        Ocupado = true;
        Confirmacion = string.Empty;
        try { await OperacionBaseDatos.EjecutarAsync(operacion); }
        finally { Ocupado = false; }
    }

    private void MostrarDetalle(JornadaRecoleccion? detalle)
    {
        UnidadesJornada = detalle?.UnidadesEquipos ?? 0;
        Jornada = detalle;
        _solicitudes = detalle?.Solicitudes ?? Array.Empty<SolicitudRecoleccion>();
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

    private void ActualizarSeleccion()
    {
        if (Disponibilidad is not { } datos)
            return;
        var seleccionadas = Seleccionadas();
        Disponibilidad = datos with { Cantidad = seleccionadas.Count, Peso = seleccionadas.Sum(s => s.PesoTotalEstimado) };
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
    public string ConfirmacionPunto => FormattableString.Invariant(
        $"Punto · {Solicitud.Latitud:0.######}, {Solicitud.Longitud:0.######}");

    [ObservableProperty] private bool seleccionada;

    internal CandidataJornada(SolicitudRecoleccion solicitud, bool seleccion, Action alCambiar) =>
        (Solicitud, seleccionada, _alCambiar) = (solicitud, seleccion, alCambiar);

    partial void OnSeleccionadaChanged(bool value) => _alCambiar();
}
