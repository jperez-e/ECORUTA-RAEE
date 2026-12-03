using CommunityToolkit.Mvvm.Input;
using Microsoft.Maui.ApplicationModel.Communication;
using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;
using ECORUTA_RAEE.ViewModels;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

internal sealed partial class DetalleCampoPage : ContentPage
{
    private readonly DetalleCampoViewModel _vm;
    private readonly VerticalStackLayout _contenido = new() { Padding = MargenPantalla, Spacing = EspacioGrupo };
    private readonly ScrollView? _scroll;
    private readonly SecuenciaParadasVisual? _secuencia;
    private int _primeraParada;
    private bool _visible;
    private bool _datosVisibles;
    private readonly Label _aviso = Texto("Cargando jornada…");
    private bool _ocupada;
    private Window? _ventana;

    private DetalleCampoPage(int jornadaId, int? solicitudId = null)
    {
        _vm = new(jornadaId, solicitudId);
        BindingContext = _vm;
        Title = solicitudId.HasValue ? "Detalle de parada" : "Detalle de jornada";
        Style = Estilo("CanvasVisual");
        _contenido.Add(new EncabezadoSecundario(Title, () => Navigation.PopModalAsync()));
        _contenido.Add(_aviso);
        if (solicitudId.HasValue)
        {
            _scroll = new ScrollView { Content = _contenido };
            Content = JornadasVisuales.Fondo(_scroll);
        }
        else
        {
            var panel = new Grid { RowDefinitions = { new(GridLength.Auto), new(GridLength.Star) } };
            _secuencia = new SecuenciaParadasVisual { Margin = new Thickness(MargenPantalla.Left, 0, MargenPantalla.Right, 0),
                ItemsUpdatingScrollMode = ItemsUpdatingScrollMode.KeepScrollOffset };
            _secuencia.Scrolled += (_, e) =>
            {
                if (e.FirstVisibleItemIndex >= 0)
                    _primeraParada = e.FirstVisibleItemIndex;
            };
            panel.Add(_contenido);
            panel.Add(_secuencia, row: 1);
            Content = JornadasVisuales.Fondo(panel);
        }
    }

    internal static DetalleCampoPage ParaJornada(int id) => new(id);

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _visible = true;
        if (_ventana is null && Window is { } ventana)
        {
            _ventana = ventana;
            ventana.Resumed += VolverDeAplicacion;
        }
        await EjecutarConConsultaAsync();
    }

    protected override void OnDisappearing()
    {
        _visible = false;
        if (_ventana is { } ventana)
        {
            ventana.Resumed -= VolverDeAplicacion;
            _ventana = null;
        }
        base.OnDisappearing();
    }

    private async void VolverDeAplicacion(object? sender, EventArgs e) => await EjecutarConConsultaAsync();

    private async Task EjecutarConConsultaAsync(Func<ConsultaCampo, Task>? accion = null, bool conservarPosicion = true)
    {
        if (_ocupada || Autenticacion.Instancia.Actual is not { Rol: RolUsuario.Recolector } actor)
            return;

        _ocupada = true;
        try
        {
            var anterior = _vm.Vista;
            var resultado = await _vm.ActualizarAsync();
            if (!_visible || Autenticacion.Instancia.Actual?.Id != actor.Id)
                return;
            if (!resultado.Correcto || resultado.Datos is null)
            {
                _datosVisibles = false;
                _contenido.Clear();
                _contenido.Add(new EncabezadoSecundario(Title, () => Navigation.PopModalAsync()));
                if (_secuencia is not null)
                {
                    _secuencia.ItemsSource = null;
                    _secuencia.Header = _secuencia.EmptyView = null;
                }
                MostrarAviso(resultado.Correcto
                    ? "La jornada ya no está programada o la parada dejó de pertenecerle. Vuelve al listado."
                    : "No se pudo actualizar la jornada. Reintenta antes de continuar.");
                return;
            }

            var consulta = resultado.Datos;
            bool cambio = !_datosVisibles || !DetalleCampoViewModel.Equivalentes(anterior, consulta);
            if (cambio)
            {
                double posicion = _scroll?.ScrollY ?? 0;
                int fila = conservarPosicion ? _primeraParada : 0;
                Mostrar(consulta);
                _datosVisibles = true;
                if (_scroll is not null)
                    await _scroll.ScrollToAsync(0, conservarPosicion ? posicion : 0, false);
                else if (_secuencia is not null && fila > 0 && fila < consulta.Paradas.Count)
                    _secuencia.ScrollTo(fila, position: ScrollToPosition.Start, animate: false);
            }
            else
                _aviso.IsVisible = false;

            if (accion is not null && _visible && Autenticacion.Instancia.Actual?.Id == actor.Id)
            {
                if (cambio)
                    MostrarAviso("Los datos cambiaron. Revisa la información actualizada y vuelve a pulsar la acción.");
                else
                    await accion(consulta);
            }
        }
        finally { _ocupada = false; }
    }

    private void MostrarAviso(string mensaje)
    {
        _aviso.Text = mensaje;
        _aviso.IsVisible = true;
        if (!_contenido.Children.Contains(_aviso))
            _contenido.Insert(1, _aviso);
        if (!_contenido.Children.OfType<Button>().Any(b => b.Text == "Actualizar"))
            _contenido.Insert(2, Boton("Actualizar", () => EjecutarConConsultaAsync()));
    }

    private void Mostrar(ConsultaCampo consulta)
    {
        _contenido.Clear();
        _contenido.Add(new EncabezadoSecundario(Title, () => Navigation.PopModalAsync()));
        _aviso.IsVisible = false;
        _contenido.Add(_aviso);
        if (_vm.SolicitudId is int id)
            MostrarParada(consulta, id);
        else
            MostrarJornada(consulta);
    }

    private void MostrarJornada(ConsultaCampo consulta)
    {
        var jornada = consulta.Resumen;
        var cabecera = new VerticalStackLayout { Spacing = EspacioGrupo, Margin = new Thickness(0, 0, 0, 8) };
        cabecera.Add(JornadasVisuales.Ficha(jornada, cancelada: false));
        cabecera.Add(JornadasVisuales.Progreso(jornada.Paradas, consulta.Recogidas, consulta.Incidencias, jornada.InicioUtc, jornada.FinUtc));
        var nota = jornada.Metodo == MetodoRuta.Antiguedad
            ? "Con ubicaciones incompletas, el orden vigente usa la fecha de registro."
            : consulta.OrdenVigente
                ? "Las distancias del mapa son aproximadas y en línea recta."
                : "Las solicitudes se muestran por fecha de registro hasta que el gestor actualice el orden.";
        cabecera.Add(new MensajeVisual { Titulo = nota, Icono = "ruta" });
        if (jornada.UbicacionesIncompletas > 0)
            cabecera.Add(new MensajeVisual { Titulo = "Hay ubicaciones por completar",
                Descripcion = "Consulta las referencias y coordina con el gestor.", Tono = TonoVisual.Ambar });
        if (jornada.Estado != JornadaRecoleccion.Finalizada)
            cabecera.Add(Boton("Ver mapa completo", () => EjecutarConConsultaAsync(vigente =>
                vigente.Resumen.Estado == JornadaRecoleccion.Finalizada ? Task.CompletedTask :
                    Navigation.PushModalAsync(new MapaJornadaPage(jornada.Id, consultaDeCampo: true)))));
        AgregarAccionesJornada(cabecera, consulta);
        cabecera.Add(new EncabezadoSeccionVisual { Titulo = consulta.OrdenVigente ? "Orden de las paradas" : "Solicitudes asociadas" });
        var filas = consulta.Paradas.Select((parada, i) =>
        {
            var s = parada.Solicitud;
            return new ItemParadaVisual(consulta.OrdenVigente ? i + 1 : null, s.CodigoSolicitud,
                JornadasVisuales.DetalleParada(s, parada.Unidades,
                    consulta.EstadoParada(s.Id) + (consulta.Resumen.Estado == JornadaRecoleccion.EnCurso &&
                        consulta.SiguientePendiente == s.Id ? " · Próxima parada sugerida" : "")),
                new AsyncRelayCommand(() => EjecutarConConsultaAsync(vigente => vigente.Indice(s.Id) < 0
                    ? Task.CompletedTask : Navigation.PushModalAsync(new DetalleCampoPage(jornada.Id, s.Id)))),
                ConectarSiguiente: consulta.OrdenVigente && i + 1 < consulta.Paradas.Count);
        }).ToArray();
        _secuencia!.Header = filas.Length == 0 ? null : cabecera;
        if (filas.Length == 0)
        {
            cabecera.Add(new MensajeVisual { Titulo = "Sin paradas para mostrar", Icono = "punto" });
            _secuencia.EmptyView = cabecera;
        }
        _secuencia.ItemsSource = filas;
    }

    private void MostrarParada(ConsultaCampo consulta, int id)
    {
        int indice = consulta.Indice(id);
        var parada = consulta.Paradas[indice];
        var solicitud = parada.Solicitud;
        bool historica = consulta.Resumen.Estado == JornadaRecoleccion.Finalizada;
        string posicion = consulta.OrdenVigente ? $"Parada {indice + 1} de {consulta.Paradas.Count}" : "Consulta de parada";
        _contenido.Add(Tarjeta(new FilaInformacionVisual { Titulo = solicitud.CodigoSolicitud, Descripcion = posicion, Icono = "punto" },
            Texto(consulta.Resumen.ZonaVisible, "VisualCaption"),
            JornadasVisuales.Orden(consulta.Resumen.Orden, consulta.Resumen.Metodo)));
        _contenido.Add(JornadasVisuales.Resultado(consulta.EstadoParada(id), consulta.Resultados.GetValueOrDefault(id), mostrarMotivo: true));

        bool tienePunto = DestinoNavegacion.PuntoDe(solicitud) is not null;
        bool tieneContacto = ContactoWhatsApp.NormalizarTelefono(solicitud) is not null;
        if (tienePunto && !historica)
        {
            var abrirMapa = Boton("Cómo llegar", () => ConParadaAsync(AbrirMapaExternoAsync));
            abrirMapa.Style = Estilo("NavigationAction");
            SemanticProperties.SetDescription(abrirMapa, "Cómo llegar. Abre Google Maps con las coordenadas de esta parada.");
            _contenido.Add(abrirMapa);
        }
        if (tieneContacto && !historica)
        {
            var llamar = Boton("Llamar", () => ConParadaAsync(AbrirMarcadorAsync));
            llamar.Style = Estilo("ContactAction");
            SemanticProperties.SetHint(llamar, "Abre el marcador con el número preparado.");
            var contactar = Boton("Contactar por WhatsApp", () => ConParadaAsync(AbrirWhatsAppAsync));
            contactar.Style = Estilo("SuccessAction");
            contactar.LineBreakMode = LineBreakMode.WordWrap;
            SemanticProperties.SetHint(contactar, "Prepara un mensaje para que puedas revisarlo y enviarlo en WhatsApp.");
            _contenido.Add(llamar);
            _contenido.Add(contactar);
        }

        var contacto = new List<View> { new EncabezadoSeccionVisual { Titulo = "Contacto de recogida" },
            new FilaInformacionVisual { Titulo = solicitud.NombreContacto ?? "Sin nombre registrado",
                Descripcion = solicitud.TelefonoContacto ?? "Sin teléfono registrado", Icono = "persona" } };
        if (!tieneContacto)
            contacto.Add(EstadoVisual("No hay un teléfono válido para contactar. Coordina con el gestor.", "ambar"));

        var ubicacion = new List<View> { new EncabezadoSeccionVisual { Titulo = "Ubicación de recogida" },
            new FilaInformacionVisual { Titulo = solicitud.LugarRecogida, Descripcion = solicitud.DireccionReferencia, Icono = "punto" } };
        if (tienePunto)
            ubicacion.Add(EstadoVisual("Punto de recogida confirmado", "verde"));
        else
            ubicacion.Add(EstadoVisual("Punto de recogida pendiente. Consulta la referencia y coordina con el gestor.", "ambar"));

        if (!historica)
            ubicacion.Add(Boton("Ver mapa interno", () => EjecutarConConsultaAsync(vigente =>
                vigente.Resumen.Estado == JornadaRecoleccion.Finalizada ? Task.CompletedTask :
                    Navigation.PushModalAsync(new MapaJornadaPage(consulta.Resumen.Id, consultaDeCampo: true, paradaInicial: id)))));
        _contenido.Add(Tarjeta(ubicacion.ToArray()));
        if (!historica)
            _contenido.Add(Tarjeta(contacto.ToArray()));

        var equipos = new List<View> { new EncabezadoSeccionVisual { Titulo = "Equipos para recoger" } };
        foreach (var equipo in consulta.Equipos)
            equipos.Add(FilaEquipoVisual.Crear(equipo));
        if (consulta.Equipos.Count == 0)
            equipos.Add(Texto("Sin equipos asociados."));
        equipos.Add(EstadoVisual($"{ParadaCampo.UnidadesVisibles(parada.Unidades)} · {solicitud.PesoTotalEstimado:0.##} kg estimados", "verde"));
        _contenido.Add(Tarjeta(equipos.ToArray()));
        if (consulta.Resumen.Estado == JornadaRecoleccion.EnCurso && !consulta.Resultados.ContainsKey(id))
        {
            var registrar = Boton("Registrar recogida", () => RegistrarParadaAsync(id, incidencia: false), true);
            registrar.Style = Estilo("SuccessAction");
            _contenido.Add(registrar);
            var incidencia = Boton("No se pudo realizar la recogida", () => RegistrarParadaAsync(id, incidencia: true));
            incidencia.Style = Estilo("WarningAction");
            incidencia.LineBreakMode = LineBreakMode.WordWrap;
            _contenido.Add(incidencia);
        }
        if (consulta.Resumen.Estado == JornadaRecoleccion.EnCurso && consulta.SiguientePendiente is int siguientePendiente && siguientePendiente != id)
            _contenido.Add(Boton("Siguiente parada pendiente", () => AbrirPendienteAsync()));

        var navegacion = DosColumnas();
        var anterior = Boton("Anterior", () => IrAdyacenteAsync(-1));
        var siguiente = Boton("Siguiente", () => IrAdyacenteAsync(1), true);
        anterior.IsEnabled = consulta.Adyacente(id, -1).HasValue;
        siguiente.IsEnabled = consulta.Adyacente(id, 1).HasValue;
        navegacion.Add(anterior);
        navegacion.Add(siguiente, 1, 0);
        _contenido.Add(navegacion);
        _contenido.Add(Texto("Consultar una parada no registra su recogida."));
    }

    private async Task IrAdyacenteAsync(int direccion)
    {
        int? destino = null;
        await EjecutarConConsultaAsync(vigente =>
        {
            if (_vm.SolicitudId is int id)
                destino = vigente.Adyacente(id, direccion);
            return Task.CompletedTask;
        });
        if (destino is int id)
        {
            _vm.Seleccionar(id);
            await EjecutarConConsultaAsync(conservarPosicion: false);
        }
    }

    private Task ConParadaAsync(Func<SolicitudRecoleccion, Task> accion) => EjecutarConConsultaAsync(datos =>
        datos.Resumen.Estado != JornadaRecoleccion.Finalizada &&
        _vm.SolicitudId is int id && datos.Indice(id) is var indice && indice >= 0
            ? accion(datos.Paradas[indice].Solicitud) : Task.CompletedTask);

    private static Grid DosColumnas() => new()
    {
        ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star) }, ColumnSpacing = 8
    };

    private async Task AbrirMapaExternoAsync(SolicitudRecoleccion solicitud)
    {
        if (DestinoNavegacion.PuntoDe(solicitud) is not { } punto)
        {
            MostrarAviso("La ubicación está pendiente. Consulta la referencia de recogida.");
            return;
        }

#if ANDROID
        if (AbrirAplicacionAndroid("com.google.android.apps.maps", DestinoNavegacion.IntentGoogleMaps(punto)))
            return;
#endif

        await AbrirAlternativaWebAsync(solicitud.Id, DestinoNavegacion.GoogleMaps(punto),
            actual => DestinoNavegacion.PuntoDe(actual) == punto,
            "Abrir Google Maps en el navegador",
            "Se compartirán las coordenadas de la parada con Google Maps.",
            "No se pudo abrir el destino. Consulta el mapa interno o la referencia de recogida.");
    }

    private async Task AbrirWhatsAppAsync(SolicitudRecoleccion solicitud)
    {
        if (ContactoWhatsApp.Preparar(solicitud) is not { } enlace)
        {
            MostrarAviso("No hay un teléfono válido para contactar por WhatsApp. Coordina con el gestor.");
            return;
        }

#if ANDROID
        if (AbrirAplicacionAndroid("com.whatsapp", enlace.AbsoluteUri) ||
            AbrirAplicacionAndroid("com.whatsapp.w4b", enlace.AbsoluteUri))
            return;
#endif

        await AbrirAlternativaWebAsync(solicitud.Id, enlace,
            actual => ContactoWhatsApp.Preparar(actual)?.AbsoluteUri == enlace.AbsoluteUri,
            "Abrir WhatsApp en el navegador",
            "Se compartirán el número y el mensaje preparado con WhatsApp. Podrás revisarlo antes de enviarlo.",
            "No se pudo abrir WhatsApp. Puedes consultar el número en el detalle y coordinar con el gestor.");
    }

    private Task AbrirMarcadorAsync(SolicitudRecoleccion solicitud)
    {
        if (ContactoWhatsApp.NormalizarTelefono(solicitud) is not { } numero)
        {
            MostrarAviso("No hay un teléfono válido. Coordina con el gestor.");
            return Task.CompletedTask;
        }
        try
        {
            if (PhoneDialer.Default.IsSupported)
            {
                PhoneDialer.Default.Open(numero);
                return Task.CompletedTask;
            }
        }
        catch (Exception ex) when (EsErrorDeApertura(ex)) { }
        MostrarAviso("El marcador telefónico no está disponible en este dispositivo.");
        return Task.CompletedTask;
    }

    private async Task AbrirAlternativaWebAsync(int solicitudId, Uri enlace, Func<SolicitudRecoleccion, bool> coincide,
        string titulo, string aviso, string error)
    {
        if (Autenticacion.Instancia.Actual is not { Rol: RolUsuario.Recolector } actor ||
            !await DisplayAlertAsync(titulo, aviso, "Abrir", "Cancelar") ||
            !PuedeContinuar(actor.Id, solicitudId))
            return;

        var consulta = await _vm.ConsultarAsync();
        if (!PuedeContinuar(actor.Id, solicitudId))
            return;
        var solicitud = consulta.Datos?.Paradas.FirstOrDefault(p => p.Solicitud.Id == solicitudId)?.Solicitud;
        if (consulta.Datos?.Resumen.Estado == JornadaRecoleccion.Finalizada || solicitud is null || !coincide(solicitud))
        {
            MostrarAviso("La jornada o los datos de la parada cambiaron. Actualiza la parada y vuelve a intentarlo.");
            return;
        }

        try
        {
            if (await Browser.Default.OpenAsync(enlace, BrowserLaunchMode.External))
                return;
        }
        catch (Exception ex) when (EsErrorDeApertura(ex)) { }

        if (_visible)
            MostrarAviso(error);
    }

    private bool PuedeContinuar(int actorId, int solicitudId) =>
        _visible && _vm.SolicitudId == solicitudId &&
        Autenticacion.Instancia.Actual is { Rol: RolUsuario.Recolector } actor && actor.Id == actorId;

    private static bool EsErrorDeApertura(Exception error) =>
        error is FeatureNotSupportedException or InvalidOperationException or ArgumentException
#if ANDROID
            or Android.Content.ActivityNotFoundException or Java.Lang.SecurityException
#endif
            ;

#if ANDROID
    private static bool AbrirAplicacionAndroid(string paquete, string enlace)
    {
        if (Platform.CurrentActivity is not { } actividad)
            return false;

        using var uri = Android.Net.Uri.Parse(enlace);
        using var intent = new Android.Content.Intent(Android.Content.Intent.ActionView, uri);
        intent.SetPackage(paquete);
        try
        {
            actividad.StartActivity(intent);
            return true;
        }
        catch (Exception ex) when (EsErrorDeApertura(ex)) { return false; }
    }
#endif
}
