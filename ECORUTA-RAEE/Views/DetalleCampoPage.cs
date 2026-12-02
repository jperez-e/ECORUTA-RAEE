using Microsoft.Maui.ApplicationModel.Communication;
using CommunityToolkit.Mvvm.Input;
using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;
using ECORUTA_RAEE.ViewModels;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

internal sealed class DetalleCampoPage : ContentPage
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

    private DetalleCampoPage(int jornadaId, int? solicitudId = null)
    {
        _vm = new(jornadaId, solicitudId);
        BindingContext = _vm;
        Title = solicitudId.HasValue ? "Detalle de parada" : "Detalle de jornada";
        Style = Estilo("CanvasVisual");
        _contenido.Add(new EncabezadoSecundario(Title, () => Navigation.PopModalAsync()));
        _contenido.Add(_aviso);
        if (solicitudId.HasValue)
            Content = _scroll = new ScrollView { Content = _contenido };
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
            Content = panel;
        }
    }

    internal static DetalleCampoPage ParaJornada(int id) => new(id);

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _visible = true;
        await EjecutarConConsultaAsync();
    }

    protected override void OnDisappearing()
    {
        _visible = false;
        base.OnDisappearing();
    }

    private async Task EjecutarConConsultaAsync(Func<ConsultaCampo, Task>? accion = null, bool conservarPosicion = true)
    {
        if (_ocupada || Autenticacion.Instancia.Actual?.Rol != RolUsuario.Recolector)
            return;

        _ocupada = true;
        try
        {
            var anterior = _vm.Vista;
            var resultado = await _vm.ActualizarAsync();
            if (!_visible)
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

            if (accion is not null)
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
        var nota = jornada.Metodo == MetodoRuta.Antiguedad
            ? "Con ubicaciones incompletas, el orden vigente usa la fecha de registro."
            : consulta.OrdenVigente
                ? "Las distancias del mapa son aproximadas y en línea recta."
                : "Las solicitudes se muestran por fecha de registro hasta que el gestor actualice el orden.";
        cabecera.Add(new MensajeVisual { Titulo = nota, Icono = "ruta" });
        if (jornada.UbicacionesIncompletas > 0)
            cabecera.Add(new MensajeVisual { Titulo = "Hay ubicaciones por completar",
                Descripcion = "Consulta las referencias y coordina con el gestor.", Tono = TonoVisual.Ambar });
        cabecera.Add(Boton("Ver mapa completo", () => EjecutarConConsultaAsync(_ =>
            Navigation.PushModalAsync(new MapaJornadaPage(jornada.Id, consultaDeCampo: true))), true));
        cabecera.Add(new EncabezadoSeccionVisual { Titulo = consulta.OrdenVigente ? "Orden de las paradas" : "Solicitudes asociadas" });
        var filas = consulta.Paradas.Select((parada, i) =>
        {
            var s = parada.Solicitud;
            return new ItemParadaVisual(consulta.OrdenVigente ? i + 1 : null, s.CodigoSolicitud,
                JornadasVisuales.DetalleParada(s, parada.Unidades, s.UbicacionPendiente ? "Ubicación pendiente" : null),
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
        string posicion = consulta.OrdenVigente ? $"Parada {indice + 1} de {consulta.Paradas.Count}" : "Consulta de parada";
        _contenido.Add(Tarjeta(new FilaInformacionVisual { Titulo = solicitud.CodigoSolicitud, Descripcion = posicion, Icono = "punto" },
            Texto(consulta.Resumen.ZonaVisible, "VisualCaption"),
            JornadasVisuales.Orden(consulta.Resumen.Orden, consulta.Resumen.Metodo)));

        var contacto = new List<View> { new EncabezadoSeccionVisual { Titulo = "Contacto de recogida" },
            new FilaInformacionVisual { Titulo = solicitud.NombreContacto ?? "Sin nombre registrado",
                Descripcion = solicitud.TelefonoContacto ?? "Sin teléfono registrado", Icono = "persona" } };
        if (Telefono(solicitud) is not null)
        {
            var acciones = DosColumnas();
            acciones.Add(Boton("Llamar", () => ConParadaAsync(s =>
                Telefono(s) is { } numero ? AbrirMarcadorAsync(numero) : Task.CompletedTask), true));
            acciones.Add(Boton("WhatsApp", () => ConParadaAsync(s =>
                Telefono(s) is { } numero ? AbrirWhatsAppAsync(numero, s.CodigoSolicitud) : Task.CompletedTask)), 1, 0);
            contacto.Add(acciones);
        }

        var ubicacion = new List<View> { new EncabezadoSeccionVisual { Titulo = "Ubicación de recogida" },
            new FilaInformacionVisual { Titulo = solicitud.LugarRecogida, Descripcion = solicitud.DireccionReferencia, Icono = "punto" } };
        if (Coordenadas.SonValidas(solicitud))
        {
            ubicacion.Add(EstadoVisual("Punto de recogida confirmado", "verde"));
            var abrirMapa = Boton("Cómo llegar", () => ConParadaAsync(AbrirMapaExternoAsync), true);
            SemanticProperties.SetDescription(abrirMapa, "Cómo llegar. Abre las coordenadas de esta parada en mapas.");
            ubicacion.Add(abrirMapa);
        }
        else
            ubicacion.Add(EstadoVisual("Punto de recogida pendiente. Consulta la referencia y coordina con el gestor.", "ambar"));

        ubicacion.Add(Boton("Ver mapa interno", () => EjecutarConConsultaAsync(_ =>
            Navigation.PushModalAsync(new MapaJornadaPage(consulta.Resumen.Id, consultaDeCampo: true, paradaInicial: id)))));
        _contenido.Add(Tarjeta(ubicacion.ToArray()));
        _contenido.Add(Tarjeta(contacto.ToArray()));

        var equipos = new List<View> { new EncabezadoSeccionVisual { Titulo = "Equipos para recoger" } };
        foreach (var equipo in consulta.Equipos)
            equipos.Add(FilaEquipoVisual.Crear(equipo));
        if (consulta.Equipos.Count == 0)
            equipos.Add(Texto("Sin equipos asociados."));
        equipos.Add(EstadoVisual($"{ParadaCampo.UnidadesVisibles(parada.Unidades)} · {solicitud.PesoTotalEstimado:0.##} kg estimados", "verde"));
        _contenido.Add(Tarjeta(equipos.ToArray()));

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
        _vm.SolicitudId is int id && datos.Indice(id) is var indice && indice >= 0
            ? accion(datos.Paradas[indice].Solicitud) : Task.CompletedTask);

    private static string? Telefono(SolicitudRecoleccion solicitud) =>
        DatosContacto.TryNormalizarTelefono(solicitud.TelefonoContacto, false, out var numero) ? numero : null;

    private static Grid DosColumnas() => new()
    {
        ColumnDefinitions = { new(GridLength.Star), new(GridLength.Star) }, ColumnSpacing = 8
    };

    private async Task AbrirMapaExternoAsync(SolicitudRecoleccion solicitud)
    {
        if (solicitud.Latitud is not double latitud || solicitud.Longitud is not double longitud ||
            PuntoRecogida.Crear(latitud, longitud) is not { } punto)
        {
            MostrarAviso("La ubicación está pendiente. Consulta la referencia de recogida.");
            return;
        }

        try
        {
#if ANDROID
            if (await AbrirMapasAndroidAsync(solicitud.Id, punto))
                return;
#else
            if (await Microsoft.Maui.ApplicationModel.Map.Default.TryOpenAsync(
                punto.Latitud, punto.Longitud, new MapLaunchOptions { Name = "Punto de recogida" }))
                return;
#endif
        }
        catch (Exception ex) when (ex is FeatureNotSupportedException or InvalidOperationException or ArgumentException
#if ANDROID
            or Android.Content.ActivityNotFoundException or Java.Lang.SecurityException
#endif
            ) { }

        if (!await DisplayAlertAsync("¿Abrir Google Maps?", "Puedes abrir el destino en el navegador. Se compartirán solo sus coordenadas.",
                "Abrir", "Cancelar") || !await SigueVigenteAsync(solicitud.Id, punto))
            return;

        try
        {
            if (await Browser.Default.OpenAsync(DestinoNavegacion.GoogleMaps(punto), BrowserLaunchMode.External))
                return;
        }
        catch (Exception ex) when (ex is FeatureNotSupportedException or InvalidOperationException or ArgumentException
#if ANDROID
            or Android.Content.ActivityNotFoundException or Java.Lang.SecurityException
#endif
            ) { }

        await DisplayAlertAsync("No se pudo abrir el destino", "Consulta el mapa interno o utiliza la referencia de recogida.", "Entendido");
    }

    private async Task<bool> SigueVigenteAsync(int solicitudId, PuntoRecogida punto)
    {
        if (Autenticacion.Instancia.Actual?.Rol == RolUsuario.Recolector && _vm.SolicitudId == solicitudId)
        {
            var consulta = await _vm.ConsultarAsync();
            var solicitud = consulta.Datos?.Paradas.FirstOrDefault(p => p.Solicitud.Id == solicitudId)?.Solicitud;
            if (solicitud?.Latitud == punto.Latitud && solicitud.Longitud == punto.Longitud)
                return true;
        }
        MostrarAviso("Cambió la jornada o el destino. Actualiza la parada y vuelve a intentarlo.");
        return false;
    }

#if ANDROID
    private const string PaqueteGoogleMaps = "com.google.android.apps.maps";

    // Algunos receptores de geo: no son mapas. Solo se entrega el punto a un receptor de cartografía.
    private static readonly HashSet<string> MapasAndroidReconocidos = new(StringComparer.Ordinal)
    {
        PaqueteGoogleMaps, "com.waze", "net.osmand", "net.osmand.plus",
        "app.organicmaps", "com.mapswithme.maps.pro", "com.here.app.maps", "com.mapfactor.navigator"
    };

    private async Task<bool> AbrirMapasAndroidAsync(int solicitudId, PuntoRecogida punto)
    {
        var actividad = Platform.CurrentActivity;
        var paquetes = actividad?.PackageManager;
        if (actividad is null || paquetes is null)
            return false;

        string coordenadas = DestinoNavegacion.Coordenadas(punto);
        using var uri = Android.Net.Uri.Parse($"geo:{coordenadas}?q={coordenadas}");
        using var destino = new Android.Content.Intent(Android.Content.Intent.ActionView, uri);
        using var categoria = new Android.Content.Intent(Android.Content.Intent.ActionMain);
        categoria.AddCategory(Android.Content.Intent.CategoryAppMaps);
        var declarados = ConsultarAplicaciones(paquetes, categoria, 0)
            .Select(r => r.ActivityInfo?.PackageName).OfType<string>().ToHashSet(StringComparer.Ordinal);
        var opciones = ConsultarAplicaciones(paquetes, destino, Android.Content.PM.PackageInfoFlags.MatchDefaultOnly)
            .Where(r => r.ActivityInfo?.PackageName is { } id &&
                (declarados.Contains(id) || MapasAndroidReconocidos.Contains(id)))
            .DistinctBy(r => r.ActivityInfo!.PackageName, StringComparer.Ordinal)
            .Select(r => (Paquete: r.ActivityInfo!.PackageName!, Nombre: r.LoadLabel(paquetes) ?? r.ActivityInfo!.PackageName!))
            .ToArray();
        if (opciones.Length == 0)
            return AbrirNavegacionGoogle(actividad, coordenadas);

        string paquete = opciones[0].Paquete;
        if (opciones.Length > 1)
        {
            var nombres = opciones.Select(o => opciones.Count(a => a.Nombre == o.Nombre) > 1
                ? $"{o.Nombre} ({o.Paquete})" : o.Nombre).ToArray();
            string? elegida = await DisplayActionSheetAsync("Abrir destino en mapas", "Cancelar", null, nombres);
            int indice = Array.IndexOf(nombres, elegida);
            if (indice < 0)
                return true;
            if (!await SigueVigenteAsync(solicitudId, punto))
                return true;
            paquete = opciones[indice].Paquete;
        }
        if (paquete == PaqueteGoogleMaps && AbrirNavegacionGoogle(actividad, coordenadas))
            return true;
        destino.SetPackage(paquete);
        actividad.StartActivity(destino);
        return true;
    }

    private static bool AbrirNavegacionGoogle(Android.App.Activity actividad, string coordenadas)
    {
        using var uri = Android.Net.Uri.Parse($"google.navigation:q={coordenadas}&mode=d");
        using var intent = new Android.Content.Intent(Android.Content.Intent.ActionView, uri);
        intent.SetPackage(PaqueteGoogleMaps);
        try
        {
            actividad.StartActivity(intent);
            return true;
        }
        catch (Android.Content.ActivityNotFoundException) { return false; }
        catch (Java.Lang.SecurityException) { return false; }
    }

    private static IList<Android.Content.PM.ResolveInfo> ConsultarAplicaciones(Android.Content.PM.PackageManager paquetes,
        Android.Content.Intent intent, Android.Content.PM.PackageInfoFlags flags)
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
            return paquetes.QueryIntentActivities(intent, Android.Content.PM.PackageManager.ResolveInfoFlags.Of((long)flags)) ?? [];
#pragma warning disable CA1422 // Android anteriores a 33 requieren esta sobrecarga.
        return paquetes.QueryIntentActivities(intent, flags) ?? [];
#pragma warning restore CA1422
    }
#endif

    private async Task AbrirMarcadorAsync(string numero)
    {
        try
        {
            if (PhoneDialer.Default.IsSupported)
            {
                PhoneDialer.Default.Open(numero);
                return;
            }
        }
        catch (Exception ex) when (ex is FeatureNotSupportedException or InvalidOperationException or ArgumentException
#if ANDROID
            or Android.Content.ActivityNotFoundException or Java.Lang.SecurityException
#endif
            ) { }

        await DisplayAlertAsync("Marcador no disponible", "Puedes consultar el número en el detalle de la parada.", "Entendido");
    }

    private async Task AbrirWhatsAppAsync(string numero, string codigo)
    {
        var mensaje = $"Hola, soy parte del equipo de recogida de EcoRuta RAEE. Me comunico contigo para coordinar la entrega de los equipos electrónicos correspondientes a la solicitud {codigo}.";
        var enlace = new Uri($"https://wa.me/{numero[1..]}?text={Uri.EscapeDataString(mensaje)}");
#if ANDROID
        var actividad = Platform.CurrentActivity;
        if (actividad is not null)
        {
            foreach (var paquete in new[] { "com.whatsapp", "com.whatsapp.w4b" })
            {
                using var destino = Android.Net.Uri.Parse(enlace.AbsoluteUri);
                using var intent = new Android.Content.Intent(Android.Content.Intent.ActionView, destino);
                intent.SetPackage(paquete);
                try
                {
                    actividad.StartActivity(intent);
                    return;
                }
                catch (Android.Content.ActivityNotFoundException) { }
                catch (Java.Lang.SecurityException) { }
            }
        }
#else
        if (await Launcher.Default.TryOpenAsync(enlace))
            return;
#endif
        await DisplayAlertAsync("WhatsApp no disponible", "Puedes consultar el número o usar el marcador telefónico.", "Entendido");
    }

}
