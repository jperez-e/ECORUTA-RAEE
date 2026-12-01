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
                _aviso.Text = "No se pudieron actualizar los datos. Vuelve a abrir la consulta para reintentar.";
                if (!_contenido.Children.Contains(_aviso))
                    _contenido.Insert(0, _aviso);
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
            _contenido.Add(Cabecera(_confirmacion ? "¡Solicitud registrada!" : solicitud.CodigoSolicitud,
                $"{solicitud.CodigoSolicitud} · {fila.ZonaConSector}"));
            _contenido.Add(Tarjeta(Texto(fila.ResumenEquipos, "TituloVisual"),
                EstadoVisual(fila.EstadoVisual, Tono(fila)), Texto(fila.ProximoPaso)));
            _contenido.Add(Tarjeta(ConIcono("listo", Texto("Solicitud registrada")),
                ConIcono(solicitud.UbicacionPendiente ? "punto" : "listo",
                    Texto(solicitud.UbicacionPendiente ? "Ubicación por completar" : "Punto de recogida confirmado")),
                ConIcono("calendario", Texto(fila.FechaProgramada is { } fecha
                    ? $"Jornada programada · {fecha:d 'de' MMMM 'de' yyyy}"
                    : "Sin jornada programada"))));
            if (!_esGestion && fila.PuedeGestionarUbicacion)
                _contenido.Add(Boton(AccionUbicacion(fila), () => Navigation.PushModalAsync(new CompletarUbicacionPage(solicitud.Id)), true));
            if (_confirmacion)
            {
                _contenido.Add(Boton("Ver solicitud", () => Navigation.PushModalAsync(new ConsultaCiudadanaPage(fila)), true));
                _contenido.Add(Boton("Volver al inicio", () => Navigation.PopModalAsync()));
                return;
            }
            _contenido.Add(Tarjeta(Texto("Contacto", "TituloVisual"),
                Texto(solicitud.NombreContacto ?? "Sin nombre registrado"),
                Texto(solicitud.TelefonoContacto ?? "Sin teléfono registrado")));
            var ubicacion = new List<View>
            {
                Texto("Ubicación", "TituloVisual"), Texto(fila.ZonaConSector), Texto(solicitud.DireccionReferencia)
            };
            if (solicitud.MostrarAvisoTerritorio && solicitud.AvisoTerritorio != fila.EstadoVisual)
                ubicacion.Add(Texto(solicitud.AvisoTerritorio));
            else if (solicitud.ZonaHistorica.Length != 0)
                ubicacion.Add(Texto($"Zona histórica: {solicitud.ZonaHistorica}"));
            _contenido.Add(Tarjeta(ubicacion.ToArray()));
            var equipos = new List<View> { Texto("Equipos electrónicos", "TituloVisual") };
            foreach (var equipo in fila.Equipos)
                equipos.Add(Texto($"{equipo.Categoria} · {equipo.Cantidad} {(equipo.Cantidad == 1 ? "unidad" : "unidades")} · {equipo.PesoEstimado:0.##} kg"));
            if (fila.Equipos.Count == 0)
                equipos.Add(Texto("Sin equipos asociados."));
            _contenido.Add(Tarjeta(equipos.ToArray()));
            if (Coordenadas.SonValidas(solicitud))
            {
                _contenido.Add(Boton("Ver ubicación", () => Navigation.PushModalAsync(MapaJornadaPage.ParaSolicitud(solicitud.Id))));
            }
        }
        if (filas.Count == 0)
            _contenido.Add(Tarjeta(Texto("La solicitud ya no está disponible.")));
    }

    private static string Tono(ResumenSolicitudCiudadana fila) => fila.FechaProgramada.HasValue ? "azul"
        : fila.Solicitud.UbicacionPendiente ? "ambar"
        : !fila.Solicitud.TerritorioConfirmado && ElegibilidadRecogida.ZonaAdmitida(fila.Solicitud.Zona) ? "verde" : "gris";

    private static string AccionUbicacion(ResumenSolicitudCiudadana fila) =>
        fila.PuedeCompletarPunto ? "Completar ubicación" : "Confirmar territorio";

    internal static Border TarjetaSolicitud(ResumenSolicitudCiudadana fila, INavigation navegacion)
    {
        var solicitud = fila.Solicitud;
        var contenido = new List<View>
        {
            Texto(solicitud.CodigoSolicitud, "TituloVisual"), EstadoVisual(fila.EstadoVisual, Tono(fila)),
            Texto(fila.ZonaConSector), Texto(solicitud.DireccionReferencia), Texto(fila.ResumenEquipos)
        };
        if (fila.FechaProgramada is { } fecha)
            contenido.Add(ConIcono("calendario", EstadoVisual($"Fecha programada · {fecha:d 'de' MMMM 'de' yyyy}", "azul")));
        if (solicitud.MostrarAvisoTerritorio && solicitud.AvisoTerritorio != fila.EstadoVisual)
            contenido.Add(Texto(solicitud.AvisoTerritorio));
        contenido.Add(Texto(fila.ProximoPaso));
        contenido.Add(Boton("Ver detalles", () => navegacion.PushModalAsync(new ConsultaCiudadanaPage(fila))));
        if (fila.PuedeGestionarUbicacion)
            contenido.Add(Boton(AccionUbicacion(fila), () => navegacion.PushModalAsync(new CompletarUbicacionPage(solicitud.Id))));
        return Tarjeta(contenido.ToArray());
    }
}
