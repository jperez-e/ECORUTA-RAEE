using ECORUTA_RAEE.Models;

namespace ECORUTA_RAEE.Views;

public partial class SelectorUbicacionPage
{
    private static readonly TimeSpan EsperaGps = TimeSpan.FromSeconds(25);
    private const string PermisoSolicitado = "ecoruta.mapa.permiso-ubicacion-solicitado";

    private async void Gps_Clicked(object? sender, EventArgs e)
    {
        if (_ocupada || _cerrando || _confirmandoSalida)
            return;

        _ocupada = true;
        DetenerBusqueda();
        OcultarResultados();
        ActualizarBotones();
        GpsActividad.IsRunning = GpsActividad.IsVisible = true;
        Mapa.InputTransparent = true;
        try
        {
            await Consulta.HideSoftInputAsync(_vida.Token);
            Consulta.Unfocus();
            Estado.Text = "Buscando tu ubicación…";
            var permiso = await PermisoActualAsync();
            if (permiso is not (PermissionStatus.Granted or PermissionStatus.Restricted))
            {
                bool pedidoAntes = Preferences.Default.Get(PermisoSolicitado, false);
                await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
                Preferences.Default.Set(PermisoSolicitado, true);
                if (_cerrando)
                    return;
                permiso = await PermisoActualAsync();
                if (permiso is not (PermissionStatus.Granted or PermissionStatus.Restricted))
                {
                    Estado.Text = pedidoAntes && !Permissions.ShouldShowRationale<Permissions.LocationWhenInUse>()
                        ? "El permiso de ubicación está bloqueado. Puedes habilitarlo en Ajustes o usar el mapa."
                        : "Permiso de ubicación denegado. Puedes elegir el punto en el mapa.";
                    return;
                }
            }

            if (!ServiciosUbicacionActivos())
            {
                Estado.Text = "La ubicación del teléfono está desactivada. Actívala o usa el mapa.";
                return;
            }

            using var espera = CancellationTokenSource.CreateLinkedTokenSource(_vida.Token);
            espera.CancelAfter(EsperaGps);
            bool aproximada = permiso == PermissionStatus.Restricted;
            var solicitud = new GeolocationRequest(aproximada ? GeolocationAccuracy.Medium : GeolocationAccuracy.High,
                EsperaGps + TimeSpan.FromSeconds(5));
            var inicioConsulta = DateTimeOffset.UtcNow;
            Location? posicion;
            try { posicion = await Geolocation.Default.GetLocationAsync(solicitud, espera.Token); }
            catch (OperationCanceledException) when (espera.IsCancellationRequested && !_cerrando)
            {
                Estado.Text = "Se agotó el tiempo para obtener la ubicación. Inténtalo en un lugar abierto o usa el mapa.";
                return;
            }
            if (_cerrando)
                return;
            if (posicion is null)
            {
                Estado.Text = espera.IsCancellationRequested
                    ? "Se agotó el tiempo para obtener la ubicación. Puedes reintentar o usar el mapa."
                    : "El teléfono no devolvió una posición. Puedes reintentar o usar el mapa.";
                return;
            }
            if (PuntoRecogida.Crear(posicion.Latitude, posicion.Longitude) is not { } punto)
            {
                Estado.Text = "El teléfono devolvió coordenadas inválidas. Conserva el punto anterior o elige otro.";
                return;
            }
            if (_lista && !SinMapa.IsVisible)
            {
                try
                {
                    if (!await ColocarPuntoAsync(punto))
                        throw new InvalidOperationException();
                }
                catch (Exception ex) when (ex is TimeoutException or InvalidOperationException or ArgumentException)
                {
                    _puntoSinMapa = punto;
                    MostrarMapaNoDisponible();
                }
            }
            else
                _puntoSinMapa = punto;

            PrepararPunto(punto);
            bool anterior = posicion.Timestamp < inicioConsulta.AddSeconds(-2);
            Estado.Text = anterior ? "La posición del teléfono es anterior. Compruébala antes de usarla."
                : SinMapa.IsVisible || !_lista
                    ? "El teléfono devolvió una posición que el mapa no puede mostrar. Confírmala solo si corresponde."
                : aproximada || posicion.Accuracy is >= 100
                    ? "Ubicación aproximada. Ajusta el marcador si hace falta y confirma el punto."
                    : "Ubicación encontrada. Comprueba el marcador y confirma el punto.";
        }
        catch (FeatureNotEnabledException) { Estado.Text = "La ubicación del teléfono está desactivada. Actívala o usa el mapa."; }
        catch (FeatureNotSupportedException) { Estado.Text = "Este dispositivo no ofrece ubicación. Puedes usar el mapa."; }
        catch (PermissionException) { Estado.Text = "Android no concedió acceso a la ubicación. Revisa el permiso o usa el mapa."; }
        catch (OperationCanceledException) when (_cerrando) { }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            Estado.Text = "No se pudo obtener una posición del teléfono. Prueba de nuevo o usa el mapa.";
        }
        finally
        {
            Mapa.InputTransparent = false;
            GpsActividad.IsRunning = GpsActividad.IsVisible = false;
            _ocupada = false;
            ActualizarBotones();
        }
    }

    private static Task<PermissionStatus> PermisoActualAsync()
    {
#if ANDROID
        var contexto = Platform.AppContext;
        if (AndroidX.Core.Content.ContextCompat.CheckSelfPermission(contexto, Android.Manifest.Permission.AccessCoarseLocation)
            == (int)Android.Content.PM.Permission.Granted)
            return Task.FromResult(AndroidX.Core.Content.ContextCompat.CheckSelfPermission(contexto, Android.Manifest.Permission.AccessFineLocation)
                == (int)Android.Content.PM.Permission.Granted ? PermissionStatus.Granted : PermissionStatus.Restricted);
#endif
        return Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
    }

    private static bool ServiciosUbicacionActivos()
    {
#if ANDROID
        return Platform.AppContext.GetSystemService(Android.Content.Context.LocationService) is Android.Locations.LocationManager manager &&
            AndroidX.Core.Location.LocationManagerCompat.IsLocationEnabled(manager);
#else
        return true;
#endif
    }
}
