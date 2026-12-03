using ECORUTA_RAEE.Models;
using static ECORUTA_RAEE.Views.DisenoVisual;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

internal static class TarjetaSolicitudVisual
{
    internal static Border Ciudadana(ResumenSolicitudCiudadana fila, INavigation navegacion)
    {
        bool confirmar = fila.EstadoCampo == "Recogida pendiente de confirmación";
        var detalle = Boton(confirmar ? "Revisar recogida" : "Ver detalles",
            () => navegacion.PushModalAsync(new ConsultaCiudadanaPage(fila)), principal: true);
        detalle.ImageSource = "ui_informacion.png";
        var acciones = new List<View> { detalle };
        if (fila.PuedeGestionarUbicacion)
        {
            var ubicacion = Boton(fila.PuedeCompletarPunto ? "Completar ubicación" : "Confirmar territorio",
                () => navegacion.PushModalAsync(new CompletarUbicacionPage(fila.Solicitud.Id)));
            ubicacion.Style = Estilo("NavigationAction");
            ubicacion.ImageSource = "ui_punto.png";
            acciones.Add(ubicacion);
        }
        return Crear(fila.Solicitud, fila.EstadoVisual, fila.Unidades, fila.Registros, fila.FechaProgramada, acciones);
    }

    internal static Border Gestion(SolicitudGestion fila, Func<Task> detalle, Func<VisualElement, Task> opciones)
    {
        var mas = new Button { Text = "Más", Style = Estilo("CompactAction"), ImageSource = "ui_mas.png" };
        SemanticProperties.SetDescription(mas, $"Más acciones de {fila.CodigoSolicitud}");
        mas.Clicked += async (_, _) => await opciones(mas);
        var detalles = Boton("Ver detalles", detalle, principal: true);
        detalles.ImageSource = "ui_informacion.png";
        mas.Style = Estilo("QuietAction");
        return Crear(fila, fila.EstadoGestion, fila.Unidades, fila.RegistrosEquipos, fila.FechaProgramada,
            [detalles, mas], fila.ContactoVisible);
    }

    private static Border Crear(SolicitudRecoleccion solicitud, string estado, long unidades, int? registros,
        DateTime? fecha, IReadOnlyList<View> acciones, string? contacto = null)
    {
        var codigo = Texto(solicitud.CodigoSolicitud, "TituloVisual");
        SemanticProperties.SetHeadingLevel(codigo, SemanticHeadingLevel.Level2);
        var estadoView = Estado(estado);
        estadoView.MaximumWidthRequest = 170;
        estadoView.HorizontalOptions = LayoutOptions.End;
        var textos = new Grid
        {
            ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) },
            ColumnSpacing = Espacio
        };
        textos.Add(codigo, 0, 0);
        textos.Add(estadoView, 1, 0);
        var tarjeta = new VerticalStackLayout { Spacing = Espacio, Children = { textos } };
        tarjeta.Add(new FilaInformacionVisual
        {
            Titulo = "Sector y territorio", Descripcion = solicitud.LugarRecogida, Icono = "punto"
        });
        if (!string.IsNullOrWhiteSpace(solicitud.DireccionReferencia))
            tarjeta.Add(new FilaInformacionVisual { Titulo = "Dirección de referencia", Descripcion = solicitud.DireccionReferencia, Icono = "punto" });
        if (!string.IsNullOrWhiteSpace(contacto))
            tarjeta.Add(new FilaInformacionVisual { Titulo = contacto, Icono = "telefono" });
        var registrosTexto = registros is int cantidad
            ? PresentacionTexto.Cantidad(cantidad, "registro de equipo", "registros de equipos")
            : "";
        var unidadesMetrica = Metrica("Unidades físicas", "equipo", unidades.ToString("N0"), "azul", registrosTexto);
        var pesoMetrica = Metrica("Peso estimado", "peso", $"{solicitud.PesoTotalEstimado:0.##} kg", "violeta");
        tarjeta.Add(Distribuir(unidadesMetrica, pesoMetrica));
        if (fecha is { } programada)
        {
            string etiqueta = estado == "Pendiente de reprogramación" ? "Último intento" : "Fecha programada";
            tarjeta.Add(MensajeVisual.Crear($"{etiqueta} · {programada:dd/MM/yyyy}", "", "calendario", TonoVisual.Azul, compacto: true));
        }
        if (solicitud.UbicacionPendiente && estado != "Ubicación pendiente")
            tarjeta.Add(MensajeVisual.Crear("Ubicación por completar", "", "sin_ubicacion", TonoVisual.Ambar, compacto: true));
        if (solicitud.MostrarAvisoTerritorio && solicitud.AvisoTerritorio != estado)
            tarjeta.Add(MensajeVisual.Crear(solicitud.AvisoTerritorio, "", "punto", TonoVisual.Ambar, compacto: true));
        tarjeta.Add(acciones.Count == 1 ? acciones[0] : Distribuir(acciones.ToArray()));
        var borde = Tarjeta(tarjeta);
        borde.Margin = new Thickness(0, 0, 0, Espacio);
        return borde;
    }

    internal static View Estado(string estado) => estado switch
    {
        "Programada" => new EtiquetaEstadoVisual { Estado = EstadoOperativoVisual.Programada },
        "En recolección" => MensajeVisual.Crear(estado, "", "ruta", TonoVisual.Azul, compacto: true),
        "Completada" or "Recogida confirmada" => MensajeVisual.Crear(estado, "", "listo", TonoVisual.Verde, compacto: true),
        "Recogida pendiente de confirmación" or "Pendiente de reprogramación" => MensajeVisual.Crear(estado, "", "reloj", TonoVisual.Azul, compacto: true),
        "Incidencia" or "En revisión" or "Inconformidad reportada" => MensajeVisual.Crear(estado, "", "advertencia", TonoVisual.Ambar, compacto: true),
        "Disponible para jornada" => new EtiquetaEstadoVisual { Estado = EstadoOperativoVisual.Disponible },
        "Territorio por confirmar" => new EtiquetaEstadoVisual { Estado = EstadoOperativoVisual.TerritorioPorConfirmar },
        "Ubicación pendiente" => new EtiquetaEstadoVisual { Estado = EstadoOperativoVisual.SinUbicacion },
        "Pendiente" => new EtiquetaEstadoVisual { Estado = EstadoOperativoVisual.Pendiente },
        _ => MensajeVisual.Crear(estado, "", estado == "Territorio por revisar" ? "advertencia" : "reloj",
            estado == "Territorio por revisar" ? TonoVisual.Ambar : TonoVisual.Neutro, compacto: true)
    };
}
