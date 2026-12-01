using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;
using SQLite;

namespace ECORUTA_RAEE.ViewModels;

internal partial class EstadisticasViewModel : ObservableObject
{
    private CancellationTokenSource? _consulta;
    private bool _visible;
    public FiltrosTerritorialesViewModel Territorio { get; } = new();

    public EstadisticasViewModel() => Territorio.Cambio += () =>
    {
        Panel = null;
        if (_visible)
            _ = ActualizarAsync();
    };

    [RelayCommand]
    private void RestablecerFiltros() => Territorio.Restablecer();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TienePanel))]
    private PanelAmbiental? panel;

    [ObservableProperty]
    private bool cargando;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TieneError))]
    private string error = string.Empty;

    public bool TienePanel => Panel is not null;
    public bool TieneError => Error.Length > 0;

    [RelayCommand]
    public async Task ActualizarAsync()
    {
        if (!_visible)
            return;
        _consulta?.Cancel();
        using var consulta = new CancellationTokenSource();
        _consulta = consulta;
        Cargando = true;
        Error = string.Empty;
        try
        {
            Territorio.Cargar(await ServicioTerritorial.Instancia.CargarAsync().WaitAsync(consulta.Token));
            var datos = await EstadisticasAmbientalesService.Instancia.ObtenerAsync(Territorio.Ambito, consulta.Token);
            consulta.Token.ThrowIfCancellationRequested();
            Panel = datos;
        }
        catch (OperationCanceledException) when (consulta.IsCancellationRequested) { }
        catch (Exception ex) when (ex is SQLiteException or IOException or UnauthorizedAccessException
            or InvalidOperationException or TypeInitializationException or DllNotFoundException)
        {
            if (!consulta.IsCancellationRequested)
            {
                Debug.WriteLine(ex);
                Panel = null;
                Error = "No se pudo cargar el panel ambiental. Pulsa Actualizar para intentarlo de nuevo.";
            }
        }
        finally
        {
            if (ReferenceEquals(_consulta, consulta))
            {
                _consulta = null;
                Cargando = false;
            }
        }
    }

    internal Task ActivarAsync()
    {
        _visible = true;
        return ActualizarAsync();
    }

    internal void Desactivar()
    {
        _visible = false;
        _consulta?.Cancel();
    }
}
