using ECORUTA_RAEE.Services;

namespace ECORUTA_RAEE.Views;

public partial class SelectorUbicacionPage
{
    private const string MensajeInicialBusqueda = "Escribe solo una dirección o lugar. La búsqueda y la consulta del punto usan un servicio externo.";
    private const string ArchivoClave = "Mapa/geoapify-key.txt";
    private readonly SugerenciasDireccion _sugerencias = new();

    private async void Consulta_TextChanged(object? sender, TextChangedEventArgs e) =>
        await BuscarDireccionesAsync(explicita: false);

    private async void Buscar_Clicked(object? sender, EventArgs e) =>
        await BuscarDireccionesAsync(explicita: true);

    private async Task BuscarDireccionesAsync(bool explicita)
    {
        DetenerBusqueda();
        OcultarResultados();
        string texto = Consulta.Text?.Trim() ?? "";
        LimpiarBusqueda.IsVisible = texto.Length > 0;
        if (_cerrando || _ocupada || _confirmandoSalida)
            return;
        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            EstadoBusquedaLabel.Text = "Sin conexión. Puedes usar el GPS o continuar con la referencia.";
            return;
        }
        if (SugerenciasDireccion.EsTelefono(texto))
        {
            EstadoBusquedaLabel.Text = "Busca una dirección o lugar sin incluir teléfonos.";
            return;
        }
        if (!SugerenciasDireccion.EsConsultaValida(texto))
        {
            EstadoBusquedaLabel.Text = explicita ? "Escribe al menos 3 letras o números." : MensajeInicialBusqueda;
            return;
        }

        EstadoBusquedaLabel.Text = MensajeInicialBusqueda;
        await _sugerencias.ConsultarAsync(texto, explicita, _vida.Token, async (consulta, token) =>
        {
            if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
                return new BusquedaMapa(EstadoBusqueda.NoDisponible);
            var clave = await LeerClaveAsync(token);
            var servicio = BusquedaDirecciones.Instancia;
            return explicita
                ? await servicio.BuscarAsync(consulta, clave, token, _contexto, _encuadre)
                : await servicio.AutocompletarAsync(consulta, clave, token, _contexto, _encuadre);
        },
        () => BuscandoDireccion.IsVisible = BuscandoDireccion.IsRunning = true,
        MostrarResultados);
    }

    private void MostrarResultados(BusquedaMapa respuesta)
    {
        BuscandoDireccion.IsVisible = BuscandoDireccion.IsRunning = false;
        EstadoBusquedaLabel.Text = respuesta.Estado switch
        {
            EstadoBusqueda.Resultados => "Elige una dirección para colocar el marcador.",
            EstadoBusqueda.SinResultados => "Sin sugerencias. Prueba con otra calle o sector.",
            EstadoBusqueda.SinClave or EstadoBusqueda.ClaveRechazada => "La búsqueda no está disponible. Puedes usar el mapa o el GPS.",
            EstadoBusqueda.Limite => "Límite de búsquedas alcanzado. Intenta más tarde o usa el mapa.",
            _ when Connectivity.Current.NetworkAccess != NetworkAccess.Internet => "Se perdió la conexión. Puedes continuar con la referencia.",
            _ => "No se pudo buscar. Revisa la conexión o usa el mapa."
        };
        if (respuesta.Estado == EstadoBusqueda.Resultados)
        {
            BindableLayout.SetItemsSource(ListaResultados, respuesta.Direcciones);
            PanelResultados.IsVisible = true;
        }
    }

    private static async Task<string?> LeerClaveAsync(CancellationToken cancelar)
    {
        try
        {
            if (!await FileSystem.AppPackageFileExistsAsync(ArchivoClave))
                return null;
            using var archivo = await FileSystem.OpenAppPackageFileAsync(ArchivoClave);
            using var lector = new StreamReader(archivo);
            return (await lector.ReadToEndAsync(cancelar)).Trim();
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException)
        {
            return null;
        }
    }

    private async void Resultado_Clicked(object? sender, EventArgs e)
    {
        if (_cerrando || _ocupada || _confirmandoSalida || !PanelResultados.IsVisible ||
            sender is not Button { CommandParameter: DireccionEncontrada resultado } ||
            BindableLayout.GetItemsSource(ListaResultados) is not IReadOnlyList<DireccionEncontrada> vigentes ||
            !vigentes.Contains(resultado))
            return;
        if (!_lista)
        {
            EstadoBusquedaLabel.Text = "Espera a que se abra el mapa para elegir el resultado.";
            return;
        }

        _ocupada = true;
        DetenerBusqueda();
        OcultarResultados();
        ActualizarBotones();
        Mapa.InputTransparent = true;
        try
        {
            await Consulta.HideSoftInputAsync(_vida.Token);
            Consulta.Unfocus();
            if (await ColocarPuntoAsync(resultado.Punto))
            {
                PrepararPunto(resultado.Punto);
                EstadoBusquedaLabel.Text = MensajeInicialBusqueda;
                Estado.Text = "Ajusta el marcador si hace falta y confirma el punto.";
            }
            else
                Estado.Text = "No se pudo colocar el marcador. Puedes elegir un punto en el mapa.";
        }
        catch (OperationCanceledException) when (_cerrando) { }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or ArgumentException)
        {
            Estado.Text = "No se pudo actualizar el mapa. Puedes elegir otro punto.";
        }
        finally
        {
            Mapa.InputTransparent = false;
            _ocupada = false;
            ActualizarBotones();
        }
    }

    private void LimpiarBusqueda_Clicked(object? sender, EventArgs e)
    {
        DetenerBusqueda();
        OcultarResultados();
        Consulta.Text = "";
        EstadoBusquedaLabel.Text = MensajeInicialBusqueda;
    }

    private void DetenerBusqueda()
    {
        _sugerencias.Cancelar();
        BuscandoDireccion.IsVisible = BuscandoDireccion.IsRunning = false;
    }

    private void OcultarResultados()
    {
        PanelResultados.IsVisible = false;
        BindableLayout.SetItemsSource(ListaResultados, null);
    }

    private async void Geoapify_Tapped(object? sender, TappedEventArgs e) =>
        await AbrirEnNavegadorAsync("https://www.geoapify.com/");
}
