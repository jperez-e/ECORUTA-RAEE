using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;
using ECORUTA_RAEE.ViewModels;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

internal sealed class CompletarUbicacionPage : ContentPage
{
    private PuntoRecogida? _punto;
    private readonly TerritorioSolicitudViewModel _territorio = new();
    private string _sectorOriginal = "";
    private bool _puedeConfirmarTerritorio;
    private bool _guardando;
    private bool _cerrando;

    private readonly int _id;
    private bool _cargando;
    private bool _cargada;

    internal CompletarUbicacionPage(int id)
    {
        _id = id;
        Title = "Completar ubicación";
        Style = Estilo("CanvasVisual");
        Content = JornadasVisuales.Fondo(Tarjeta(
            new IndicadorCargaVisual { Ocupado = true, Mensaje = "Consultando ubicación…" }));
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_cargando || _cargada)
            return;
        _cargando = true;
        try
        {
            await OperacionBaseDatos.EjecutarAsync(async () =>
            {
                var fila = (await SolicitudService.Instancia.ObtenerVistaCiudadanaAsync(_id)).SingleOrDefault();
                if (fila is { PuedeGestionarUbicacion: true })
                {
                    _territorio.Cargar(await ServicioTerritorial.Instancia.CargarAsync(), fila.Solicitud);
                    _sectorOriginal = _territorio.Sector;
                    _puedeConfirmarTerritorio = fila.PuedeConfirmarTerritorio;
                    Mostrar(fila);
                    _cargada = true;
                }
                else
                    Content = Boton("Solicitud no disponible · Volver", () => Navigation.PopModalAsync());
            });
        }
        finally { _cargando = false; }
    }

    private void Mostrar(SolicitudCiudadana fila)
    {
        var solicitud = fila.Solicitud;
        Title = "Completar ubicación";
        Style = Estilo("CanvasVisual");
        var estado = Texto(solicitud.UbicacionPendiente ? "Ubicación por completar" : "La solicitud ya tiene un punto de recogida.");
        var contenido = new VerticalStackLayout { Padding = MargenPantalla, Spacing = EspacioGrupo };
        contenido.Add(new EncabezadoSecundario(Title, ConfirmarSalidaAsync));
        contenido.Add(Tarjeta(new FilaInformacionVisual { Titulo = solicitud.CodigoSolicitud, Icono = "punto",
            Descripcion = $"{solicitud.LugarRecogida} · {solicitud.DireccionReferencia}" }));
        var editor = new EditorTerritorio();
        if (fila.PuedeConfirmarTerritorio)
        {
            editor.Usar(_territorio);
            contenido.Add(Tarjeta(new EncabezadoSeccionVisual { Titulo = "Territorio por confirmar",
                Descripcion = "Selecciona el territorio que corresponde a la referencia y al punto de recogida." }, editor));
        }
        contenido.Add(Tarjeta(ConIcono("punto", estado)));
        if (fila.PuedeCompletarPunto)
        {
            var elegirMapa = Boton("Elegir en el mapa", () => OperacionBaseDatos.EjecutarAsync(async () =>
                await Navigation.PushModalAsync(new SelectorUbicacionPage(_punto, _territorio.ContextoMapa,
                    fila.PuedeConfirmarTerritorio, (punto, sugerencia) =>
                {
                    if (sugerencia is not null && fila.PuedeConfirmarTerritorio)
                        _territorio.AplicarSugerencia(sugerencia);
                    _punto = punto;
                    estado.Text = "Punto seleccionado. Guarda para aplicar el cambio.";
                }, solicitud.TerritorioConfirmado ? null : solicitud.ZonaHistorica))));
            elegirMapa.Style = Estilo("NavigationAction");
            SemanticProperties.SetDescription(elegirMapa,
                "Seleccionar o ajustar el punto opcional de recogida en el mapa.");
            contenido.Add(elegirMapa);
        }
        var scroll = new ScrollView { Content = contenido };
        contenido.Add(Boton("Guardar ubicación", GuardarAsync, principal: true));
        Content = JornadasVisuales.Fondo(scroll);

        async Task GuardarAsync()
        {
            if (_cerrando || _guardando)
                return;
            bool confirmaTerritorio = fila.PuedeConfirmarTerritorio &&
                (_territorio.HaySeleccion || _territorio.Sector != _sectorOriginal || _punto is null);
            if (confirmaTerritorio && !_territorio.Validar(obligatorio: true))
            {
                if (editor.PrimerCampoConError is { } campo)
                {
                    await scroll.ScrollToAsync(campo, ScrollToPosition.Start, true);
                    campo.Focus();
                }
                return;
            }
            if (!confirmaTerritorio && _punto is null)
            {
                estado.Text = "Selecciona un punto en el mapa.";
                return;
            }
            if (confirmaTerritorio && (!solicitud.UbicacionPendiente || _punto is not null) &&
                !await DisplayAlertAsync("Revisar punto de recogida",
                    "Confirma que el punto seleccionado corresponde al territorio y a la referencia.",
                    "Sí, guardar", "Seguir editando"))
                return;
            _guardando = true;
            contenido.IsEnabled = false;
            try
            {
                await OperacionBaseDatos.EjecutarAsync(async () =>
                {
                    if (await SolicitudService.Instancia.ConfirmarUbicacionTerritorialAsync(solicitud,
                        confirmaTerritorio ? _territorio.Direccion : null, _punto))
                        await Navigation.PopModalAsync();
                    else
                        estado.Text = "La solicitud cambió o pertenece a una jornada activa. Actualiza el listado antes de guardar.";
                });
            }
            finally
            {
                contenido.IsEnabled = true;
                _guardando = false;
            }
        }
    }

    private async Task ConfirmarSalidaAsync()
    {
        if (_cerrando || _guardando)
            return;
        _cerrando = true;
        try
        {
            if ((_punto is not null || (_puedeConfirmarTerritorio && (_territorio.HaySeleccion || _territorio.Sector != _sectorOriginal))) &&
                !await DisplayAlertAsync("Cambios sin guardar",
                "La ubicación seleccionada todavía no se ha guardado.", "Descartar", "Seguir editando"))
                return;
            if (Navigation.ModalStack.LastOrDefault() == this)
                await Navigation.PopModalAsync();
        }
        finally { _cerrando = false; }
    }

    protected override bool OnBackButtonPressed()
    {
        _ = ConfirmarSalidaAsync();
        return true;
    }
}
