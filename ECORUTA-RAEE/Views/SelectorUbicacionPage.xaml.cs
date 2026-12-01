using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using ECORUTA_RAEE.Models;

namespace ECORUTA_RAEE.Views;

public partial class SelectorUbicacionPage : ContentPage
{
    private const string OrigenLocal = "about:blank";
    private const string Atribucion = "https://www.openstreetmap.org/copyright";
    private readonly string _sesion = Guid.NewGuid().ToString("N");
    private readonly PuntoRecogida? _inicial;
    private readonly Action<SeleccionUbicacion> _alConfirmar;
    private readonly Action<PuntoRecogida>? _alConfirmarPunto;
    private readonly CancellationTokenSource _vida = new();
    private bool _iniciada;
    private bool _lista;
    private bool _ocupada;
    private bool _cerrando;

    private PuntoRecogida? _puntoPreparado;
    private PuntoRecogida? _puntoSinMapa;
    private PuntoRecogida? _ultimoConsultado;
    private bool _consultaRealizada;
    private int _revision;
    private bool _actualizandoZona;
    private readonly bool _requierePunto;
    private readonly bool _conservarZonaFormulario;
    private string? _zonaSugeridaEnConflicto;

    internal SelectorUbicacionPage(PuntoRecogida? inicial, string? zona, string? sector,
        Action<SeleccionUbicacion> alConfirmar, bool bloquearZona = false, bool requierePunto = false,
        bool conservarZonaFormulario = false)
    {
        InitializeComponent();
        _inicial = inicial;
        _puntoPreparado = inicial;
        _alConfirmar = alConfirmar;
        _requierePunto = requierePunto;
        _conservarZonaFormulario = conservarZonaFormulario;
        Zona.ItemsSource = bloquearZona && zona is not null ? new[] { zona } : ElegibilidadRecogida.Zonas.ToArray();
        Zona.SelectedItem = zona;
        Sector.Text = sector;
        Sector.IsEnabled = Zona.IsEnabled = !bloquearZona;
        if (_conservarZonaFormulario)
            ModoManual.Text = "Usar sin sugerencia";
    }

    internal SelectorUbicacionPage(PuntoRecogida? inicial, Action<PuntoRecogida> alConfirmarPunto)
        : this(inicial, null, null, _ => { }, requierePunto: true)
    {
        _alConfirmarPunto = alConfirmarPunto;
        ModoManual.IsVisible = false;
        EstadoBusquedaLabel.Text = "Escribe solo una dirección o lugar. La búsqueda usa un servicio externo.";
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_iniciada)
            return;

        _iniciada = true;
        bool internet = Connectivity.Current.NetworkAccess == NetworkAccess.Internet;
        ActualizarBotones();
        if (!internet)
            EstadoBusquedaLabel.Text = "Sin conexión. Puedes usar el GPS o continuar con la referencia.";
        try
        {
            var recursos = await Task.WhenAll(
                LeerRecursoAsync("selector.html"), LeerRecursoAsync("Leaflet/leaflet.css"),
                LeerRecursoAsync("Leaflet/leaflet.js"), LeerRecursoAsync("selector.js"));
            if (_cerrando)
                return;

            string config = JsonSerializer.Serialize(new
            {
                sesion = _sesion,
                inicial = _inicial is null ? null : new[] { _inicial.Latitud, _inicial.Longitud },
                internet
            });
            string html = recursos[0]
                .Replace("<!--LEAFLET_CSS-->", recursos[1])
                .Replace("/*LEAFLET_JS*/", recursos[2])
                .Replace("/*SELECTOR_JS*/", recursos[3])
                .Replace("/*CONFIG*/", config);
            Mapa.Source = new HtmlWebViewSource { Html = html, BaseUrl = OrigenLocal };
            await EsperarMapaAsync();
        }
        catch (OperationCanceledException) when (_cerrando)
        {
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException)
        {
            MostrarMapaNoDisponible();
        }
    }

    private static async Task<string> LeerRecursoAsync(string nombre)
    {
        using var recurso = await FileSystem.OpenAppPackageFileAsync("Mapa/" + nombre);
        using var lector = new StreamReader(recurso);
        return await lector.ReadToEndAsync();
    }

    private async void Mapa_Navigating(object? sender, WebNavigatingEventArgs e)
    {
        if (!_lista && (string.IsNullOrEmpty(e.Url) || e.Url == OrigenLocal))
            return;

        e.Cancel = true;
        if (e.Url == Atribucion)
            await AbrirEnNavegadorAsync(Atribucion);
    }

    private async Task EsperarMapaAsync()
    {
        // Android may omit Navigated for an inline HtmlWebViewSource.
        using var espera = CancellationTokenSource.CreateLinkedTokenSource(_vida.Token);
        espera.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            while (true)
            {
                await Task.Delay(250, espera.Token);
                var sesion = await Mapa.EvaluateJavaScriptAsync("window.ecoruta?.sesion")
                    .WaitAsync(espera.Token);
                if (sesion == _sesion || sesion == JsonSerializer.Serialize(_sesion))
                    break;
            }

            // Una posición obtenida durante la carga también debe llegar al marcador.
            while (_puntoSinMapa is { } punto && punto != _inicial)
            {
                if (!await ColocarPuntoAsync(punto))
                {
                    MostrarMapaNoDisponible();
                    return;
                }
                if (_puntoSinMapa == punto)
                    break;
            }
            _lista = true;
        }
        catch (OperationCanceledException) when (!_cerrando)
        {
            MostrarMapaNoDisponible();
            return;
        }
        ActualizarBotones();
        if (_puntoSinMapa is null)
            Estado.Text = "Toca el mapa o usa tu ubicación.";
    }

    private void MostrarMapaNoDisponible()
    {
        SinMapa.IsVisible = true;
        Estado.Text = "No se pudo cargar el mapa. Puedes usar el GPS o volver al formulario.";
        ActualizarBotones();
    }

    private void ActualizarBotones()
    {
        Gps.IsEnabled = !_ocupada && !_cerrando;
        Consulta.IsEnabled = !_ocupada && !_cerrando;
        bool puedeElegir = (_lista || _puntoSinMapa is not null || _inicial is not null) && !_ocupada && !_cerrando;
        ConsultarZona.IsEnabled = puedeElegir;
        ModoManual.IsEnabled = puedeElegir || (!_requierePunto && !_ocupada && !_cerrando);
        Confirmar.IsEnabled = !_ocupada && !_cerrando && (!_requierePunto || _puntoPreparado is not null) &&
            SeleccionUbicacion.Crear(_puntoPreparado, Zona.SelectedItem as string, Sector.Text) is not null;
        Confirmar.Text = _puntoPreparado is null ? "Confirmar zona" : "Confirmar ubicación";
    }

    private async Task<PuntoRecogida?> LeerPuntoAsync()
    {
        if (!_lista || SinMapa.IsVisible)
            return _puntoSinMapa ?? _inicial;

        string? mensaje = await Mapa.EvaluateJavaScriptAsync("window.ecoruta?.leer()")
            .WaitAsync(TimeSpan.FromSeconds(5), _vida.Token);
        return PuntoRecogida.LeerSeleccion(mensaje, _sesion);
    }

    private void MostrarZona(string titulo, string detalle)
    {
        PanelZona.IsVisible = true;
        TituloZona.Text = titulo;
        DetalleZona.Text = detalle;
        ActualizarBotones();
    }

    private void PrepararPunto(PuntoRecogida? punto)
    {
        if (punto == _puntoPreparado)
            return;
        _revision++;
        _puntoPreparado = punto;
        _zonaSugeridaEnConflicto = null;
        if (_conservarZonaFormulario)
            _consultaRealizada = false;
        if (Zona.IsEnabled && !_conservarZonaFormulario)
            Zona.SelectedItem = null;
    }

    private void Zona_Cambiada(object? sender, EventArgs e)
    {
        if (!_actualizandoZona)
            _revision++;
        Sector.IsVisible = Zona.SelectedItem as string == "Otra zona";
        ActualizarBotones();
    }

    private void Sector_Cambiado(object? sender, TextChangedEventArgs e) => ActualizarBotones();

    private async void ConsultarZona_Clicked(object? sender, EventArgs e) => await PrepararZonaAsync(true);
    private async void ModoManual_Clicked(object? sender, EventArgs e) => await PrepararZonaAsync(false);

    private async Task PrepararZonaAsync(bool consultar)
    {
        if (_cerrando || _ocupada)
            return;
        _ocupada = true;
        DetenerBusqueda();
        OcultarResultados();
        ActualizarBotones();
        try
        {
            var punto = await LeerPuntoAsync();
            if ((consultar || _requierePunto) && punto is null)
            {
                Estado.Text = "Elige primero un punto válido en el mapa.";
                return;
            }
            PrepararPunto(punto);

            if (_alConfirmarPunto is not null && punto is not null)
            {
                await CerrarAsync(null, punto);
                return;
            }

            if (!Zona.IsEnabled)
            {
                if (await ConfirmarConZonaDelFormularioAsync(punto))
                    return;
                MostrarZona("Zona de la jornada", "Para cambiarla, el gestor debe cancelar primero la jornada activa.");
                return;
            }
            if (!consultar || Connectivity.Current.NetworkAccess != NetworkAccess.Internet || punto == _inicial || (_consultaRealizada && punto == _ultimoConsultado))
            {
                if (_zonaSugeridaEnConflicto is { } sugerida)
                {
                    MostrarDiscrepancia(sugerida);
                    return;
                }
                if (await ConfirmarConZonaDelFormularioAsync(punto))
                    return;
                MostrarZona("Confirma tu zona", "Selecciona la zona que corresponde al punto o a la referencia.");
                return;
            }

            MostrarZona("Buscando zona…", "También puedes seleccionar tu zona manualmente.");
            int revision = _revision;
            BuscandoZona.IsVisible = BuscandoZona.IsRunning = true;
            var resultado = await Services.BusquedaDirecciones.Instancia.SugerirZonaAsync(
                punto!, await LeerClaveAsync(_vida.Token), _vida.Token);
            var vigente = await LeerPuntoAsync();
            if (_cerrando)
                return;
            if (vigente != punto)
            {
                PrepararPunto(vigente);
                MostrarPuntoCambiado();
                return;
            }
            _ultimoConsultado = punto;
            _consultaRealizada = true;

            if (revision != _revision)
            {
                MostrarZona("Confirma tu zona", "Se conservó tu selección manual.");
                return;
            }

            if (resultado.Zona is { } zona)
            {
                if (_conservarZonaFormulario && Zona.SelectedItem is string elegida)
                {
                    if (SeleccionUbicacion.HayDiscrepancia(elegida, zona))
                    {
                        _zonaSugeridaEnConflicto = zona;
                        MostrarDiscrepancia(zona);
                        return;
                    }
                    if (await ConfirmarConZonaDelFormularioAsync(punto))
                        return;
                }
                _actualizandoZona = true;
                try { Zona.SelectedItem = zona; }
                finally { _actualizandoZona = false; }
                MostrarZona($"Zona sugerida: {zona}", "Confirma que corresponde al punto. Puedes corregir la sugerencia.");
                return;
            }

            if (await ConfirmarConZonaDelFormularioAsync(punto))
                return;

            MostrarZona("Necesitamos confirmar tu zona", resultado.Estado switch
            {
                Services.EstadoBusqueda.Limite => "La búsqueda alcanzó su límite. Elige la zona manualmente.",
                Services.EstadoBusqueda.SinResultados => "El mapa no identificó una zona clara del catálogo. Elígela manualmente.",
                _ => "La sugerencia no está disponible. Elige la zona manualmente."
            });
        }
        catch (OperationCanceledException) when (_cerrando) { }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or TimeoutException)
        {
            if (_alConfirmarPunto is null)
                MostrarZona("Necesitamos confirmar tu zona", "Elige la zona manualmente o vuelve al formulario.");
            else
                Estado.Text = "No se pudo confirmar el punto. Inténtalo de nuevo o vuelve al formulario.";
        }
        finally
        {
            BuscandoZona.IsVisible = BuscandoZona.IsRunning = false;
            _ocupada = false;
            ActualizarBotones();
        }
    }

    private async Task<bool> ConfirmarConZonaDelFormularioAsync(PuntoRecogida? punto)
    {
        if (!_conservarZonaFormulario || punto is null ||
            SeleccionUbicacion.Crear(punto, Zona.SelectedItem as string, Sector.Text) is not { } seleccion)
            return false;
        await CerrarAsync(seleccion);
        return true;
    }

    private void MostrarDiscrepancia(string sugerida) =>
        MostrarZona($"Posible discrepancia · Sugerencia: {sugerida}",
            "Revisa la zona de recogida y confirma la correcta. La sugerencia es aproximada.");

    private void MostrarPuntoCambiado()
    {
        if (_conservarZonaFormulario)
        {
            PanelZona.IsVisible = false;
            Estado.Text = "El punto cambió. Pulsa Usar este punto para continuar con el marcador actualizado.";
        }
        else
            MostrarZona("El punto cambió", "Usa el punto actualizado para sugerir una zona o elígela manualmente.");
    }

    private async void Confirmar_Clicked(object? sender, EventArgs e)
    {
        if (_ocupada || _cerrando)
            return;
        _ocupada = true;
        DetenerBusqueda();
        OcultarResultados();
        ActualizarBotones();
        try
        {
            var punto = await LeerPuntoAsync();
            if (punto != _puntoPreparado)
            {
                PrepararPunto(punto);
                MostrarPuntoCambiado();
                return;
            }
            if ((!_requierePunto || punto is not null) &&
                SeleccionUbicacion.Crear(punto, Zona.SelectedItem as string, Sector.Text) is { } seleccion)
                await CerrarAsync(seleccion);
        }
        catch (OperationCanceledException) when (_cerrando) { }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or TimeoutException)
        {
            Estado.Text = "No se pudo confirmar. Inténtalo de nuevo o vuelve al formulario.";
        }
        finally
        {
            _ocupada = false;
            ActualizarBotones();
        }
    }

    private async Task<bool> ColocarPuntoAsync(PuntoRecogida punto)
    {
        string operacion = Guid.NewGuid().ToString("N");
        long vence = DateTimeOffset.UtcNow.AddSeconds(4).ToUnixTimeMilliseconds();
        string script = string.Create(CultureInfo.InvariantCulture,
            $"window.ecoruta?.colocar('{operacion}', {punto.Latitud:R}, {punto.Longitud:R}, {vence})");
        try
        {
            var colocada = await Mapa.EvaluateJavaScriptAsync(script).WaitAsync(TimeSpan.FromSeconds(5), _vida.Token);
            if (PuntoRecogida.LeerSeleccion(colocada, _sesion) == punto)
                return true;
        }
        catch (Exception ex) when (ex is TimeoutException or InvalidOperationException or ArgumentException) { }

        try
        {
            await Mapa.EvaluateJavaScriptAsync($"window.ecoruta?.restaurar('{operacion}')")
                .WaitAsync(TimeSpan.FromSeconds(2), _vida.Token);
        }
        catch (Exception ex) when (ex is TimeoutException or InvalidOperationException or ArgumentException) { }
        return false;
    }

    private async Task AbrirEnNavegadorAsync(string url)
    {
        try { await Launcher.Default.OpenAsync(new Uri(url)); }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            Estado.Text = "No se pudo abrir el navegador. Puedes seguir usando el selector.";
        }
    }

    private async void Volver_Clicked(object? sender, EventArgs e)
    {
        try { await CerrarAsync(null); }
        catch (InvalidOperationException ex)
        {
            Debug.WriteLine(ex);
            Estado.Text = "No se pudo cerrar el selector. Inténtalo de nuevo.";
        }
    }

    protected override bool OnBackButtonPressed()
    {
        if (_cerrando)
            return true;

        _cerrando = true;
        DetenerBusqueda();
        _vida.Cancel();
        return base.OnBackButtonPressed();
    }

    private async Task CerrarAsync(SeleccionUbicacion? seleccion, PuntoRecogida? punto = null)
    {
        if (_cerrando || Navigation.ModalStack.LastOrDefault() != this)
            return;

        _cerrando = true;
        try { await Navigation.PopModalAsync(); }
        catch
        {
            _cerrando = false;
            throw;
        }
        DetenerBusqueda();
        _vida.Cancel();
        if (seleccion is not null)
            _alConfirmar(seleccion);
        if (punto is not null)
            _alConfirmarPunto?.Invoke(punto);
    }
}
