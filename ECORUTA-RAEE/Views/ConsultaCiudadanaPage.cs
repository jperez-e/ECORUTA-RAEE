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
        Content = _scroll = new ScrollView { Content = _contenido };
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
                Boton("Reportar inconformidad", () => ResponderAsync(fila, jornada, confirmar: false))));
        }
        if (fila.Intentos.Count == 0)
            return;
        _contenido.Add(new EncabezadoSeccionVisual { Titulo = "Seguimiento de la recogida" });
        _contenido.Add(Tarjeta(new FilaInformacionVisual { Titulo = "Solicitud registrada", Icono = "panel",
            Descripcion = fila.Solicitud.FechaRegistro.ToString("g") }));
        foreach (var intento in fila.Intentos)
        {
            var eventos = new List<View>
            {
                new FilaInformacionVisual { Titulo = intento.EstadoJornada == JornadaRecoleccion.Cancelada
                    ? "Programación cancelada" : "Fecha programada",
                    Descripcion = $"{intento.FechaProgramada:d} · {intento.Recolector ?? "Pendiente de asignación"}", Icono = "calendario" }
            };
            var hitos = new List<(long Utc, string Titulo, string? Detalle)>();
            if (intento.InicioUtc is long inicio)
                hitos.Add((inicio, "Jornada iniciada", null));
            if (intento.FechaUtc is long resultado)
                hitos.Add((resultado, intento.Tipo == "Recogida" ? "Recogida registrada" : "Incidencia registrada", intento.Motivo));
            if (intento.FechaRespuestaUtc is long respuesta)
                hitos.Add((respuesta, intento.Respuesta == "Confirmacion" ? "Recogida confirmada" : "Inconformidad reportada", intento.DescripcionCiudadana));
            if (intento.FinUtc is long fin)
                hitos.Add((fin, "Jornada finalizada", null));
            if (intento.FechaResolucionUtc is long resolucion)
                hitos.Add((resolucion, intento.Resolucion == "Reprogramar" ? "Nueva programación autorizada" : "Caso cerrado sin recogida confirmada",
                    intento.Justificacion));
            eventos.AddRange(hitos.OrderBy(h => h.Utc).Select(h => Evento(h.Titulo, h.Utc, h.Detalle)));
            _contenido.Add(Tarjeta(eventos.ToArray()));
        }
    }

    private static View Evento(string titulo, long utc, string? descripcion) => new FilaInformacionVisual
    {
        Titulo = titulo, Icono = "reloj",
        Descripcion = string.Join(" · ", new[] { new DateTime(utc, DateTimeKind.Utc).ToLocalTime().ToString("g"), descripcion }
            .Where(x => !string.IsNullOrWhiteSpace(x)))
    };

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
