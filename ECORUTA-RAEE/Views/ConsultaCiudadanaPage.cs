using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;
using ECORUTA_RAEE.ViewModels;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

internal sealed class ConsultaCiudadanaPage : ContentPage
{
    private readonly int _id;
    private readonly bool _confirmacion;
    private readonly VerticalStackLayout _contenido = new() { Padding = MargenPantalla, Spacing = EspacioGrupo };
    private readonly Label _aviso = Texto("Cargando solicitudes…");
    private readonly ScrollView _scroll;
    private double _posicion;
    private bool _cargando;
    private bool _respondiendo;
    private readonly bool _esGestion;

    internal ConsultaCiudadanaPage(int solicitudId) : this(solicitudId, esGestion: true, confirmacion: false) { }

    internal ConsultaCiudadanaPage(ResumenSolicitudCiudadana fila, bool confirmacion = false)
        : this(fila.Solicitud.Id, esGestion: false, confirmacion: confirmacion) { }

    private ConsultaCiudadanaPage(int solicitudId, bool esGestion, bool confirmacion)
    {
        _id = solicitudId;
        _esGestion = esGestion;
        _confirmacion = confirmacion;
        Title = confirmacion ? "Solicitud registrada" : "Detalle de solicitud";
        Style = Estilo("CanvasVisual");
        _scroll = new ScrollView { Content = new VerticalStackLayout
        {
            Padding = MargenPantalla,
            Spacing = EspacioGrupo,
            Children =
            {
                new Border { Style = Estilo("CabeceraVisual"), Content = Texto("Seguimiento de tu recogida", "HeroTitle") },
                _contenido
            }
        } };
        Content = JornadasVisuales.Fondo(_scroll);
        _contenido.Add(_aviso);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await CargarAsync();
    }

    private async Task CargarAsync()
    {
        if (_cargando)
            return;
        _cargando = true;
        try
        {
            if (!await OperacionBaseDatos.EjecutarAsync(async () =>
            {
                var filas = await SolicitudService.Instancia.ObtenerVistaCiudadanaAsync(_id);
                Mostrar(filas);
                if (_posicion > 0)
                    await _scroll.ScrollToAsync(0, _posicion, animated: false);
            }))
            {
                _contenido.Clear();
                _contenido.Add(new EncabezadoSecundario(Title, () => Navigation.PopModalAsync()));
                _aviso.Text = "No se pudieron actualizar los datos.";
                _contenido.Add(_aviso);
                _contenido.Add(Boton("Reintentar", CargarAsync));
            }
        }
        finally { _cargando = false; }
    }

    protected override void OnDisappearing()
    {
        _posicion = _scroll.ScrollY;
        base.OnDisappearing();
    }

    private void Mostrar(IReadOnlyList<SolicitudCiudadana> filas)
    {
        _contenido.Clear();
        _contenido.Add(new EncabezadoSecundario(Title, () => Navigation.PopModalAsync()));
        if (filas.FirstOrDefault() is { } fila)
        {
            var solicitud = fila.Solicitud;
            string estado = fila.EstadoCampo ?? (_esGestion ? SolicitudGestion.EstadoDe(solicitud, fila.FechaProgramada.HasValue) : fila.EstadoVisual);
            _contenido.Add(new MensajeVisual { Titulo = solicitud.CodigoSolicitud,
                Descripcion = _confirmacion ? "Tu solicitud se guardó correctamente." : fila.ProximoPaso,
                Icono = _confirmacion ? "listo" : "panel", Tono = _confirmacion ? TonoVisual.Verde : TonoVisual.Neutro });
            _contenido.Add(Tarjeta(TarjetaSolicitudVisual.Estado(estado), new ResumenEquiposVisual
            {
                Registros = fila.Registros, Unidades = fila.Unidades, Peso = solicitud.PesoTotalEstimado
            }));
            if (fila.FechaProgramada is { } fecha)
            {
                var recogida = new List<View> { DisenoVisual.Fila(new BloqueFechaVisual { Fecha = fecha },
                    new FilaInformacionVisual { Titulo = estado == "Pendiente de reprogramación" ? "Último intento programado" : "Fecha programada",
                        Descripcion = $"{fecha:dd/MM/yyyy} · {fila.ZonaConSector}", Icono = "calendario" }) };
                if (fila.RecolectorResponsable is { } responsable)
                    recogida.Add(new FilaInformacionVisual { Titulo = responsable, Descripcion = "Recolector responsable", Icono = "persona" });
                if (fila.FechaResultadoUtc is long ticks)
                    recogida.Add(new FilaInformacionVisual { Titulo = estado,
                        Descripcion = $"Registrada el {new DateTime(ticks, DateTimeKind.Utc).ToLocalTime():g}", Icono = "reloj" });
                _contenido.Add(Tarjeta(recogida.ToArray()));
            }
            if (!_esGestion && fila.PuedeGestionarUbicacion)
                _contenido.Add(Boton(AccionUbicacion(fila), () => Navigation.PushModalAsync(new CompletarUbicacionPage(solicitud.Id)), true));
            if (_confirmacion)
            {
                _contenido.Add(new FilaInformacionVisual { Titulo = fila.ZonaConSector, Icono = "punto",
                    Descripcion = solicitud.UbicacionPendiente ? "Ubicación por completar" : "Punto de recogida confirmado" });
                _contenido.Add(Texto(fila.ProximoPaso));
                _contenido.Add(Boton("Ver solicitud", () => Navigation.PushModalAsync(new ConsultaCiudadanaPage(fila)), true));
                _contenido.Add(Boton("Volver al inicio", () => Navigation.PopModalAsync()));
                return;
            }
            _contenido.Add(Tarjeta(new EncabezadoSeccionVisual { Titulo = "Contacto" },
                new FilaInformacionVisual { Titulo = solicitud.NombreContacto ?? "Sin nombre registrado",
                    Descripcion = solicitud.TelefonoContacto ?? "Sin teléfono registrado", Icono = "persona" }));
            var ubicacion = new List<View>
            {
                new EncabezadoSeccionVisual { Titulo = "Ubicación de recogida" },
                new FilaInformacionVisual { Titulo = fila.ZonaConSector, Descripcion = solicitud.DireccionReferencia, Icono = "punto" },
                new MensajeVisual
                {
                    Titulo = solicitud.UbicacionPendiente ? "Ubicación por completar" : "Punto de recogida confirmado",
                    Icono = solicitud.UbicacionPendiente ? "sin_ubicacion" : "listo",
                    Tono = solicitud.UbicacionPendiente ? TonoVisual.Ambar : TonoVisual.Verde
                }
            };
            if (solicitud.MostrarAvisoTerritorio && solicitud.AvisoTerritorio != estado)
                ubicacion.Add(Texto(solicitud.AvisoTerritorio));
            else if (solicitud.ZonaHistorica.Length != 0)
                ubicacion.Add(Texto($"Zona histórica: {solicitud.ZonaHistorica}"));
            if (Coordenadas.SonValidas(solicitud))
                ubicacion.Add(Boton("Ver ubicación", () => Navigation.PushModalAsync(MapaJornadaPage.ParaSolicitud(solicitud.Id))));
            _contenido.Add(Tarjeta(ubicacion.ToArray()));
            var equipos = new List<View> { new EncabezadoSeccionVisual { Titulo = "Equipos electrónicos" } };
            foreach (var equipo in fila.Equipos)
                equipos.Add(FilaEquipoVisual.Crear(equipo));
            if (fila.Equipos.Count == 0)
                equipos.Add(Texto("Sin equipos asociados."));
            _contenido.Add(Tarjeta(equipos.ToArray()));
            MostrarSeguimiento(fila);
        }
        if (filas.Count == 0)
            _contenido.Add(new MensajeVisual { Titulo = "La solicitud ya no está disponible", Tono = TonoVisual.Ambar });
    }

    private void MostrarSeguimiento(SolicitudCiudadana fila)
    {
        if (fila.JornadaParaResponder is int jornada && !_esGestion)
        {
            _contenido.Add(Tarjeta(
                new EncabezadoSeccionVisual { Titulo = "¿Recogieron tus equipos?", Descripcion = "Confirma si recibiste el servicio." },
                Boton("Confirmar recogida", () => ResponderAsync(fila, jornada, confirmar: true), true),
                BotonAdvertencia("Reportar inconformidad", () => ResponderAsync(fila, jornada, confirmar: false))));
        }
        if (fila.Intentos.Count == 0)
            return;
        _contenido.Add(new EncabezadoSeccionVisual { Titulo = "Seguimiento de la recogida" });
        var hitos = new List<(string Titulo, string Detalle, bool Atencion)>
        {
            ("Solicitud registrada", fila.Solicitud.FechaRegistro.ToString("g"), false)
        };
        foreach (var intento in fila.Intentos)
        {
            hitos.Add((intento.EstadoJornada == JornadaRecoleccion.Cancelada ? "Programación cancelada" : "Fecha programada",
                $"{intento.FechaProgramada:d} · {intento.Recolector ?? "Pendiente de asignación"}",
                intento.EstadoJornada == JornadaRecoleccion.Cancelada));
            var eventosIntento = new List<(long Utc, string Titulo, string? Detalle)>();
            if (intento.InicioUtc is long inicio)
                eventosIntento.Add((inicio, "Jornada iniciada", null));
            if (intento.FechaUtc is long resultado)
                eventosIntento.Add((resultado, intento.Tipo == "Recogida" ? "Recogida registrada" : "Incidencia registrada", intento.Motivo));
            if (intento.FechaRespuestaUtc is long respuesta)
                eventosIntento.Add((respuesta, intento.Respuesta == "Confirmacion" ? "Recogida confirmada" : "Inconformidad reportada", intento.DescripcionCiudadana));
            if (intento.FinUtc is long fin)
                eventosIntento.Add((fin, "Jornada finalizada", null));
            if (intento.FechaResolucionUtc is long resolucion)
                eventosIntento.Add((resolucion, intento.Resolucion == "Reprogramar" ? "Nueva programación autorizada" : "Caso cerrado sin recogida confirmada",
                    intento.Justificacion));
            hitos.AddRange(eventosIntento.OrderBy(h => h.Utc).Select(h => (h.Titulo,
                string.Join(" · ", new[] { FechaLocal(h.Utc), h.Detalle }.Where(x => !string.IsNullOrWhiteSpace(x))),
                h.Titulo.Contains("incidencia", StringComparison.OrdinalIgnoreCase)
                    || h.Titulo.Contains("inconformidad", StringComparison.OrdinalIgnoreCase)
                    || h.Titulo.Contains("cerrado", StringComparison.OrdinalIgnoreCase))));
        }
        _contenido.Add(Tarjeta(CrearLineaSeguimiento(hitos)));
    }

    private static Button BotonAdvertencia(string texto, Func<Task> accion)
    {
        var boton = Boton(texto, accion);
        boton.Style = Estilo("WarningAction");
        return boton;
    }

    private static View CrearLineaSeguimiento(IReadOnlyList<(string Titulo, string Detalle, bool Atencion)> hitos)
    {
        var linea = new VerticalStackLayout { Spacing = 0 };
        for (int i = 0; i < hitos.Count; i++)
        {
            var (titulo, detalle, atencion) = hitos[i];
            var marcador = new VerticalStackLayout
            {
                WidthRequest = 20, HorizontalOptions = LayoutOptions.Center, Spacing = 0,
                Children =
                {
                    new Border
                    {
                        WidthRequest = 12, HeightRequest = 12, Padding = 0, StrokeThickness = 0,
                        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 6 },
                        BackgroundColor = ColorRecurso(atencion ? "SemanticAmberTrack" : "AccentGreen"),
                        HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Start
                    }
                }
            };
            if (i < hitos.Count - 1)
            {
                var conector = new BoxView
                {
                    WidthRequest = 2, HeightRequest = 28, HorizontalOptions = LayoutOptions.Center
                };
                conector.SetAppThemeColor(BoxView.ColorProperty, ColorRecurso("BorderColor"), ColorRecurso("NightBorder"));
                marcador.Add(conector);
            }
            var texto = new VerticalStackLayout
            {
                Spacing = 3, Padding = new Thickness(4, 0, 0, 12),
                Children = { Texto(titulo, "VisualLabelStrong"), Texto(detalle, "VisualCaption") }
            };
            var fila = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) }, ColumnSpacing = 10 };
            fila.Add(marcador, 0, 0);
            fila.Add(texto, 1, 0);
            linea.Add(fila);
        }
        SemanticProperties.SetDescription(linea, "Línea de seguimiento con hitos persistidos de la solicitud");
        return linea;
    }

    private static string FechaLocal(long ticks) => new DateTime(ticks, DateTimeKind.Utc).ToLocalTime().ToString("g");

    private async Task ResponderAsync(SolicitudCiudadana fila, int jornada, bool confirmar)
    {
        if (_respondiendo || _cargando)
            return;
        _respondiendo = true;
        try
        {
            string? descripcion = null;
            if (!confirmar)
            {
                descripcion = await DisplayPromptAsync("Reportar inconformidad", "Describe lo ocurrido con la recogida.",
                    "Continuar", "Volver", maxLength: 500);
                if (descripcion is null)
                    return;
                if (string.IsNullOrWhiteSpace(descripcion))
                {
                    await DisplayAlertAsync("Descripción necesaria", "Describe el problema antes de enviar el reporte.", "Entendido");
                    return;
                }
            }
            if (!await DisplayAlertAsync(confirmar ? "Confirmar recogida" : "Enviar inconformidad",
                confirmar ? $"Confirma que entregaste los equipos de {fila.Solicitud.CodigoSolicitud} al recolector."
                    : $"El gestor revisará tu reporte sobre {fila.Solicitud.CodigoSolicitud}.",
                confirmar ? "Confirmar recogida" : "Enviar reporte", "Volver"))
                return;
            bool aplicada = false;
            bool correcta = await OperacionBaseDatos.EjecutarAsync(async () =>
                aplicada = await SeguimientoRecogidaService.ResponderAsync(jornada, fila.Solicitud.Id, confirmar, descripcion));
            if (correcta)
                await DisplayAlertAsync(aplicada ? (confirmar ? "Recogida confirmada" : "Reporte registrado") : "La solicitud cambió",
                    aplicada ? (confirmar ? "Gracias por confirmar la recogida de tus equipos." : "Puedes consultar el estado del reporte en el seguimiento.")
                        : "El intento ya no está disponible para esta acción.", "Aceptar");
            await CargarAsync();
        }
        finally { _respondiendo = false; }
    }

    private static string AccionUbicacion(ResumenSolicitudCiudadana fila) =>
        fila.PuedeCompletarPunto ? "Completar ubicación" : "Confirmar territorio";

}
