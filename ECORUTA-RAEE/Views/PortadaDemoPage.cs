using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;
using ECORUTA_RAEE.ViewModels;
using static ECORUTA_RAEE.Views.TarjetasDemo;
using static ECORUTA_RAEE.Views.DisenoVisual;

namespace ECORUTA_RAEE.Views;

internal sealed class PortadaDemoPage : ContentPage
{
    private readonly RolUsuario _perfil;
    private readonly PortadaDemoViewModel _vm;
    private readonly VerticalStackLayout _contenido = new() { Padding = MargenPantalla, Spacing = EspacioGrupo };
    private View? _aviso;
    private bool _cargando;
    private bool _visible;

    internal PortadaDemoPage(RolUsuario perfil)
    {
        _perfil = perfil;
        BindingContext = _vm = new(perfil);
        Title = perfil.ToString();
        Style = Estilo("CanvasVisual");
        Content = new ScrollView { Content = _contenido };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _visible = true;
        await CargarAsync();
    }

    private async Task CargarAsync()
    {
        if (_cargando || !_visible)
            return;
        _cargando = true;
        var carga = new IndicadorCargaVisual { Ocupado = true, Mensaje = "Actualizando la portada…" };
        try
        {
            if (_aviso is not null)
            {
                _contenido.Remove(_aviso);
                _aviso = null;
            }
            if (_contenido.Children.Count == 0)
                _contenido.Add(CrearEncabezado());
            _contenido.Insert(1, carga);
            var cargada = await _vm.CargarAsync();
            if (!_visible)
                return;
            if (!cargada)
            {
                if (_perfil == RolUsuario.Recolector)
                {
                    _contenido.Clear();
                    _contenido.Add(CrearEncabezado());
                    _aviso = Tarjeta(new MensajeVisual
                    {
                        Titulo = "No se pudieron cargar tus jornadas",
                        Descripcion = "Vuelve a intentar la consulta para recuperar los indicadores.",
                        Tono = TonoVisual.Ambar
                    }, Boton("Reintentar", CargarAsync));
                }
                else
                {
                    _aviso = new MensajeVisual
                    {
                        Titulo = "No se pudieron actualizar los datos",
                        Descripcion = "Vuelve a Inicio para consultar la información más reciente.",
                        Tono = TonoVisual.Ambar
                    };
                }
                _contenido.Insert(1, _aviso);
                return;
            }

            _contenido.Clear();
            _contenido.Add(CrearEncabezado());
            switch (_perfil)
            {
                case RolUsuario.Ciudadano: MostrarSolicitudes(); break;
                case RolUsuario.Gestor: MostrarPanel(); break;
                case RolUsuario.Recolector: MostrarCampo(); break;
            }
        }
        finally
        {
            _contenido.Remove(carga);
            _cargando = false;
        }
    }

    protected override void OnDisappearing()
    {
        _visible = false;
        base.OnDisappearing();
    }

    private View CrearEncabezado()
    {
        string? nombre = Autenticacion.Instancia.Actual?.Nombre;
        var (titulo, detalle) = _perfil switch
        {
            RolUsuario.Ciudadano => (nombre is null ? "Mis recogidas" : $"Hola, {nombre}", "Organiza la recogida de tus equipos electrónicos."),
            RolUsuario.Gestor => ("Centro de operaciones", "Supervisa las solicitudes y organiza las jornadas de recogida."),
            _ => (nombre is null ? "Trabajo de campo" : $"Hola, {nombre}", "Consulta las jornadas de recogida disponibles.")
        };
        var encabezado = new VerticalStackLayout { Spacing = 4 };
        if (_perfil == RolUsuario.Ciudadano)
        {
            var nueva = Boton("+ Nueva solicitud", () => NavegacionCuenta.AbrirNuevaSolicitudAsync(this), true);
            nueva.Style = Estilo("HeroAction");
            SemanticProperties.SetDescription(nueva, "Crear una nueva solicitud");
            nueva.Margin = new Thickness(0, Espacio, 0, 0);
            encabezado.Add(nueva);
        }
        return new Border
        {
            Style = Estilo("GreenHero"),
            Content = new VerticalStackLayout
            {
                Spacing = Espacio,
                Children =
                {
                    new Label { Text = "ECORUTA RAEE · GESTIÓN AMBIENTAL", Style = Estilo("HeroSupporting"), FontSize = 11 },
                    new Label { Text = titulo, Style = Estilo("HeroTitle"), LineBreakMode = LineBreakMode.WordWrap },
                    new Label { Text = detalle, Style = Estilo("HeroSupporting"), LineBreakMode = LineBreakMode.WordWrap },
                    encabezado
                }
            }
        };
    }

    private void MostrarSolicitudes()
    {
        if (_vm.PortadaCiudadana is not { } portada)
            return;
        if (portada.Total == 0)
            _contenido.Add(new MensajeVisual { Titulo = "Aún no tienes solicitudes", Icono = "equipo",
                Descripcion = "Usa Nueva solicitud para empezar a registrar tus equipos.", Tono = TonoVisual.Verde });
        else
        {
            _contenido.Add(Distribuir(
                Metrica("Solicitudes registradas", "panel", portada.Total),
                Metrica("Pendientes de recogida", "reloj", portada.Pendientes, "ambar"),
                Metrica("Con recogida programada", "calendario", portada.Programadas, "azul"),
                Metrica("Peso estimado registrado", "peso", $"{portada.Peso:0.##} kg", "violeta")));
            if (portada.EnRecoleccion + portada.Recogidas + portada.Incidencias + portada.EnRevision + portada.Completadas > 0)
                _contenido.Add(Distribuir(Metrica("En recolección", "ruta", portada.EnRecoleccion, "azul"),
                    Metrica("Recogidas por confirmar", "equipo", portada.Recogidas),
                    Metrica("Incidencias", "advertencia", portada.Incidencias, "ambar"),
                    Metrica("En revisión", "reloj", portada.EnRevision, "ambar"),
                    Metrica("Completadas", "listo", portada.Completadas)));
            var destacados = new HashSet<int>();
            if (portada.Recogidas > 0)
            {
                _contenido.Add(new EncabezadoSeccionVisual { Titulo = "Confirma tus recogidas",
                    Descripcion = PresentacionTexto.Cantidad(portada.Recogidas, "recogida por confirmar", "recogidas por confirmar") });
                foreach (var fila in portada.PorConfirmar)
                {
                    _contenido.Add(TarjetaCiudadana(fila));
                    destacados.Add(fila.Solicitud.Id);
                }
            }
            if (portada.Proxima is { } proxima)
            {
                _contenido.Add(new EncabezadoSeccionVisual { Titulo = "Próxima recogida programada" });
                _contenido.Add(TarjetaCiudadana(proxima, destacarFecha: true));
                destacados.Add(proxima.Solicitud.Id);
            }
            if (portada.PorCompletar > 0)
            {
                _contenido.Add(new EncabezadoSeccionVisual { Titulo = "Necesitan tu atención",
                    Descripcion = PresentacionTexto.Cantidad(portada.PorCompletar, "solicitud para revisar", "solicitudes para revisar") });
                foreach (var pendiente in portada.RequierenAtencion.Where(r => destacados.Add(r.Solicitud.Id)))
                    _contenido.Add(TarjetaCiudadana(pendiente));
            }
            var recientes = portada.Recientes.Where(r => !destacados.Contains(r.Solicitud.Id)).ToArray();
            if (recientes.Length > 0)
            {
                _contenido.Add(new EncabezadoSeccionVisual { Titulo = "Solicitudes recientes" });
                foreach (var fila in recientes)
                    _contenido.Add(TarjetaCiudadana(fila));
            }
            _contenido.Add(Boton("Ver todas mis solicitudes", () => Shell.Current.GoToAsync(RutasCuenta.SolicitudesCiudadano)));
        }
        _contenido.Add(new EncabezadoSeccionVisual { Titulo = "Ayuda" });
        _contenido.Add(Boton("¿Qué equipos puedo registrar?", () => DisplayAlertAsync(
            "Categorías disponibles", string.Join(", ", DatosEquipo.Categorias) +
            ". Elige la categoría y describe los equipos que quieres entregar.", "Entendido")));
        _contenido.Add(Boton("¿Cómo funciona EcoRuta?", () => DisplayAlertAsync(
            "Cómo funciona EcoRuta", "Registra tus equipos y añade un punto en el mapa. Sin internet puedes guardar la referencia y completar el punto después. Consulta aquí la fecha si se programa una jornada.", "Entendido")));
    }

    private Border TarjetaCiudadana(ResumenSolicitudCiudadana fila, bool destacarFecha = false)
    {
        var cabecera = new FilaInformacionVisual { Titulo = fila.Solicitud.CodigoSolicitud,
            Descripcion = fila.ZonaConSector, Icono = "panel" };
        var estado = fila.EstadoCampo is not (null or "Programada") ? null
            : fila.FechaProgramada.HasValue ? EstadoOperativoVisual.Programada
            : fila.PuedeCompletarPunto ? EstadoOperativoVisual.SinUbicacion
            : fila.PuedeConfirmarTerritorio ? EstadoOperativoVisual.TerritorioPorConfirmar
            : (EstadoOperativoVisual?)null;
        View identidad = destacarFecha ? Fila(new BloqueFechaVisual { Fecha = fila.FechaProgramada }, cabecera) : cabecera;
        var detalles = new VerticalStackLayout { Spacing = Espacio, Children = { identidad } };
        detalles.Add(estado is { } etiqueta ? new EtiquetaEstadoVisual { Estado = etiqueta } : TarjetaSolicitudVisual.Estado(fila.EstadoVisual));
        detalles.Add(Texto($"{ParadaCampo.UnidadesVisibles(fila.Unidades)} · {fila.Solicitud.PesoTotalEstimado:0.##} kg estimados"));
        if (!destacarFecha && fila.FechaProgramada is { } fecha)
        {
            var fechaVisible = Texto($"Fecha programada · {fecha.ToString("D", System.Globalization.CultureInfo.GetCultureInfo("es-DO"))}", "VisualCaption");
            detalles.Add(fechaVisible);
        }
        if (fila.PuedeGestionarUbicacion)
            detalles.Add(Boton(fila.PuedeCompletarPunto ? "Completar ubicación" : "Confirmar territorio",
                () => Navigation.PushModalAsync(new CompletarUbicacionPage(fila.Solicitud.Id)), true));
        bool porConfirmar = fila.EstadoCampo == "Recogida pendiente de confirmación";
        detalles.Add(Boton(porConfirmar ? "Revisar recogida" : "Ver detalles",
            () => Navigation.PushModalAsync(new ConsultaCiudadanaPage(fila)), porConfirmar));
        return Tarjeta(detalles);
    }

    private void MostrarCampo()
    {
        if (_vm.PortadaCampo is not { } campo)
            return;
        if (campo.EnCurso is { } activa)
            _contenido.Add(Tarjeta(new EncabezadoSeccionVisual { Titulo = "Jornada en curso" },
                Texto($"{activa.ZonaVisible} · {activa.Fecha:dd/MM/yyyy}", "VisualLabelStrong"),
                Boton("Continuar jornada", () => Navigation.PushModalAsync(DetalleCampoPage.ParaJornada(activa.Id)), true)));
        if (campo.Jornadas == 0 && campo.EnCurso is null)
        {
            _contenido.Add(new MensajeVisual { Titulo = "Todavía no tienes jornadas asignadas", Icono = "calendario",
                Descripcion = "El gestor te asignará las próximas recogidas." });
        }
        else
        {
            _contenido.Add(Distribuir(
                Metrica("Jornadas pendientes", "calendario", campo.Jornadas, "azul"),
                Metrica("Paradas pendientes", "punto", campo.Paradas),
                Metrica("Unidades por recoger", "equipo", campo.Unidades),
                Metrica("Peso estimado", "peso", $"{campo.Peso:0.##} kg")));
            var proxima = campo.Proxima;
            _contenido.Add(new EncabezadoSeccionVisual { Titulo = "Próxima jornada" });
            if (proxima is null)
                _contenido.Add(new MensajeVisual { Titulo = "Sin fechas próximas", Icono = "calendario",
                    Descripcion = "Puedes consultar las jornadas que aún figuran como programadas en el listado." });
            else
            {
                var identidad = Fila(new BloqueFechaVisual { Fecha = proxima.Fecha }, new FilaInformacionVisual
                    { Titulo = proxima.ZonaVisible, Descripcion = proxima.TipoAgrupacion, Icono = "punto" });
                var orden = proxima.Orden switch
                {
                    EstadoOrdenCampo.Vigente => (View)new EtiquetaEstadoVisual { Estado = EstadoOperativoVisual.RutaDisponible },
                    EstadoOrdenCampo.Desactualizado => new EtiquetaEstadoVisual { Estado = EstadoOperativoVisual.RutaDesactualizada },
                    _ => new MensajeVisual { Titulo = proxima.EstadoOrden, Icono = "ruta" }
                };
                _contenido.Add(Tarjeta(identidad, new EtiquetaEstadoVisual { Estado = EstadoOperativoVisual.Programada },
                    Texto($"{proxima.ParadasVisibles} · {ParadaCampo.UnidadesVisibles(proxima.Unidades)} · {proxima.Peso:0.##} kg estimados"),
                    orden, Boton("Ver jornada", () => Navigation.PushModalAsync(DetalleCampoPage.ParaJornada(proxima.Id)), true)));
            }
        }
        _contenido.Add(Boton("Ver listado de jornadas", () => Shell.Current.GoToAsync(RutasCuenta.JornadasCampo)));
        _contenido.Add(Boton("Historial de jornadas finalizadas", () => Navigation.PushModalAsync(new JornadasCampoPage(historial: true))));
    }

    private void MostrarPanel()
    {
        if (_vm.Panel is not { } panel)
            return;
        var resumen = Tarjeta(new EncabezadoSeccionVisual { Titulo = "Resumen operativo" },
            Distribuir(
                Metrica("Solicitudes registradas", "panel", panel.Indicadores.Solicitudes),
                Metrica("Peso estimado registrado", "peso", $"{panel.Indicadores.PesoVigente:0.##} kg", "violeta"),
                Metrica("Estado registrado Pendiente", "reloj", panel.Indicadores.Pendientes, "ambar")),
            new FilaInformacionVisual
            {
                Icono = "umbral", Titulo = panel.ElegiblesVisibles,
                Descripcion = $"{panel.PesoElegible:0.##} kg elegibles para jornadas"
            });
        resumen.Style = Estilo("ElevatedCard");
        resumen.Loaded += MostrarResumen;
        _contenido.Add(resumen);
        _contenido.Add(new EncabezadoSeccionVisual { Titulo = "Disponibilidad de recogida" });
        _contenido.Add(Distribuir(
            Metrica("Municipios listos", "listo", panel.MunicipiosDisponibles),
            Metrica("Grupos próximos", "umbral", panel.Alertas.Count(a => a.Nivel == NivelAlertaZona.Proxima), "ambar"),
            Metrica("Jornadas programadas", "calendario", panel.Jornadas.Programadas, "azul"),
            Metrica("Jornadas en curso", "ruta", panel.Jornadas.EnCurso, "azul"),
            Metrica("Jornadas finalizadas", "listo", panel.Jornadas.Finalizadas),
            Metrica("Ubicaciones pendientes", "sin_ubicacion", panel.UbicacionesPendientes, "ambar")));

        _contenido.Add(new EncabezadoSeccionVisual { Titulo = "Requieren atención" });
        if (_vm.AlertasGestion.Count == 0)
            _contenido.Add(new MensajeVisual { Titulo = "No hay alertas operativas", Icono = "listo" });
        var grupos = panel.Alertas.ToLookup(a => (a.Disponibilidad.MunicipioId,
            a.Disponibilidad.MunicipioId is null ? a.Zona : null));
        foreach (var alerta in _vm.AlertasGestion)
        {
            var fila = new FilaInformacionVisual { Titulo = alerta.Titulo, Descripcion = alerta.Detalle, Icono = alerta.Icono };
            var contenido = new VerticalStackLayout { Spacing = DisenoVisual.Espacio, Children = { fila } };
            var grupo = grupos[(alerta.MunicipioId, alerta.MunicipioId is null ? alerta.Zona : null)].FirstOrDefault();
            if (grupo is { } disponible)
            {
                contenido.Add(new EtiquetaEstadoVisual { Estado = disponible.EsLista
                    ? EstadoOperativoVisual.Disponible : EstadoOperativoVisual.ProximaAlUmbral });
                var zona = disponible.Disponibilidad;
                contenido.Add(new MedidorUmbralesVisual
                {
                    Cantidad = zona.Cantidad, MetaCantidad = zona.Umbrales.Cantidad,
                    Peso = zona.Peso, MetaPeso = zona.Umbrales.Peso
                });
            }
            contenido.Add(Boton(alerta.Accion, () => Shell.Current.GoToAsync(alerta.Ruta,
                new ShellNavigationQueryParameters { [alerta.Clave] = alerta.Valor! })));
            _contenido.Add(Tarjeta(contenido));
        }
        _contenido.Add(new EncabezadoSeccionVisual { Titulo = "Accesos rápidos" });
        var enlaces = new[] { ("Solicitudes", RutasCuenta.SolicitudesGestion, "panel"), ("Residuos", "//residuos", "equipo"),
            ("Jornadas", "//principal/jornadas", "calendario"), ("Estadísticas", "//principal/estadisticas", "estadisticas") };
        _contenido.Add(Distribuir(enlaces.Select(enlace =>
        {
            var (texto, ruta, icono) = enlace;
            var boton = Boton(texto, () => Shell.Current.GoToAsync(ruta));
            boton.ImageSource = $"ui_{icono}.png";
            boton.ContentLayout = new Button.ButtonContentLayout(Button.ButtonContentLayout.ImagePosition.Top, 3);
            return (View)boton;
        }).ToArray()));

        void MostrarResumen(object? sender, EventArgs e)
        {
            resumen.Loaded -= MostrarResumen;
            _ = DisenoVisual.MostrarCambioAsync(resumen);
        }
    }

}
