using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;

namespace ECORUTA_RAEE.ViewModels;

public abstract partial class ListadoPaginadoViewModel<T> : ObservableObject
{
    private readonly SemaphoreSlim _turno = new(1);
    private CancellationTokenSource? _consulta;
    private PaginaSolicitudes<T> _pagina = PaginaSolicitudes<T>.Preparar(0, 1);
    private int _solicitada = 1;
    private bool _restablecerPosicion;
    private bool _visible;
    internal event Action<bool>? PaginaCargada;
    public FiltrosTerritorialesViewModel Territorio { get; } = new();
    protected bool RestableciendoFiltros { get; private set; }

    protected ListadoPaginadoViewModel() => Territorio.Cambio += () =>
    {
        if (!RestableciendoFiltros)
            CambiarCriterios();
    };

    [ObservableProperty] private string textoBusqueda = "";
    [ObservableProperty] private IReadOnlyList<T> solicitudes = [];
    [ObservableProperty] private bool cargando;
    [ObservableProperty] private string aviso = "";

    protected virtual bool HayFiltros => false;
    private bool HayCriterios => TextoBusqueda.Trim().Length > 0 || HayFiltros || Territorio.Ambito != default;
    public bool MostrarVacio => !Cargando && Aviso.Length == 0;
    public bool HayAviso => Aviso.Length > 0;
    public string TituloListaVacia => HayCriterios ? "No se encontraron solicitudes" : "Todavía no hay solicitudes";
    public string DescripcionListaVacia => HayCriterios ? "Revisa los filtros o busca otro código, territorio o dirección."
        : "Cuando registres una recogida, aparecerá aquí para que puedas consultar sus datos.";
    public int TotalSolicitudes => _pagina.Total;
    public int PaginaActual => _pagina.Numero;
    public int TotalPaginas => _pagina.TotalPaginas;
    public bool MostrarPaginacion => _pagina.TotalPaginas > 1;
    public bool PuedeAnterior => !Cargando && _pagina.HayAnterior;
    public bool PuedeSiguiente => !Cargando && _pagina.HaySiguiente;
    public string ResumenPagina => _pagina.Total == 0 ? "" : $"Página {_pagina.Numero} de {_pagina.TotalPaginas}";
    public string ResumenBusqueda
    {
        get
        {
            if (_pagina.Total == 0)
                return "0 solicitudes";
            long primera = _pagina.Desplazamiento + 1;
            long ultima = _pagina.Desplazamiento + Solicitudes.Count;
            string rango = primera == ultima ? primera.ToString() : $"{primera}–{ultima}";
            return $"Mostrando {rango} de {PresentacionTexto.Cantidad(_pagina.Total, "solicitud", "solicitudes")}";
        }
    }

    partial void OnTextoBusquedaChanged(string value)
    {
        if (!RestableciendoFiltros)
            AlCambiarBusqueda();
    }
    partial void OnCargandoChanged(bool value) => NotificarControles();
    partial void OnAvisoChanged(string value)
    {
        OnPropertyChanged(nameof(MostrarVacio));
        OnPropertyChanged(nameof(HayAviso));
    }
    protected virtual void AlCambiarBusqueda() => CambiarCriterios(debounce: true);

    [RelayCommand]
    private void RestablecerFiltros() => RestablecerCriterios(RestablecerCriteriosExtra);

    protected virtual void RestablecerCriteriosExtra() { }

    protected void RestablecerCriterios(Action actualizar)
    {
        RestableciendoFiltros = true;
        try
        {
            TextoBusqueda = "";
            Territorio.Restablecer();
            actualizar();
        }
        finally { RestableciendoFiltros = false; }
        CambiarCriterios();
    }

    protected void CambiarCriterios(bool debounce = false)
    {
        _solicitada = 1;
        _restablecerPosicion = true;
        OnPropertyChanged(nameof(TituloListaVacia));
        OnPropertyChanged(nameof(DescripcionListaVacia));
        if (_visible)
            _ = RecargarAsync(debounce);
    }

    internal Task ActivarAsync()
    {
        _visible = true;
        return RecargarAsync();
    }

    internal void Desactivar()
    {
        _visible = false;
        _consulta?.Cancel();
    }

    [RelayCommand]
    private Task AnteriorAsync() => PuedeAnterior ? IrAsync(_pagina.Numero - 1) : Task.CompletedTask;

    [RelayCommand]
    private Task SiguienteAsync() => PuedeSiguiente ? IrAsync(_pagina.Numero + 1) : Task.CompletedTask;

    private Task IrAsync(int numero)
    {
        _solicitada = numero;
        _restablecerPosicion = true;
        return RecargarAsync();
    }

    internal async Task RecargarAsync(bool debounce = false)
    {
        _consulta?.Cancel();
        using var peticion = new CancellationTokenSource();
        _consulta = peticion;
        Cargando = true;
        Aviso = "";
        try
        {
            if (debounce)
                await Task.Delay(300, peticion.Token);
            await _turno.WaitAsync(peticion.Token);
            try
            {
                Territorio.Cargar(await ServicioTerritorial.Instancia.CargarAsync().WaitAsync(peticion.Token));
                var datos = await BuscarAsync(_solicitada, TextoBusqueda.Trim(), peticion.Token);
                peticion.Token.ThrowIfCancellationRequested();
                var irAlInicio = _restablecerPosicion || datos.Numero != _pagina.Numero;
                _pagina = datos;
                _solicitada = datos.Numero;
                _restablecerPosicion = false;
                if (!Equivalentes(Solicitudes, datos.Registros))
                    Solicitudes = datos.Registros;
                NotificarControles();
                PaginaCargada?.Invoke(irAlInicio);
            }
            finally { _turno.Release(); }
        }
        catch (OperationCanceledException) when (peticion.IsCancellationRequested) { }
        catch (UnauthorizedAccessException) when (!peticion.IsCancellationRequested)
        {
            _pagina = PaginaSolicitudes<T>.Preparar(0, 1);
            Solicitudes = [];
            Aviso = "Tu sesión ya no permite consultar estas solicitudes. Vuelve a iniciar sesión.";
            NotificarControles();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SQLite.SQLiteException or IOException or InvalidOperationException)
        {
            if (!peticion.IsCancellationRequested)
            {
                _solicitada = _pagina.Numero;
                Aviso = "No se pudo actualizar el listado. Pulsa Reintentar.";
            }
        }
        finally
        {
            if (ReferenceEquals(_consulta, peticion))
            {
                _consulta = null;
                Cargando = false;
            }
        }
    }

    [RelayCommand]
    private Task ReintentarAsync() => Cargando ? Task.CompletedTask : RecargarAsync();

    private void NotificarControles()
    {
        OnPropertyChanged(nameof(MostrarVacio));
        OnPropertyChanged(nameof(TotalSolicitudes));
        OnPropertyChanged(nameof(PaginaActual));
        OnPropertyChanged(nameof(TotalPaginas));
        OnPropertyChanged(nameof(MostrarPaginacion));
        OnPropertyChanged(nameof(PuedeAnterior));
        OnPropertyChanged(nameof(PuedeSiguiente));
        OnPropertyChanged(nameof(ResumenPagina));
        OnPropertyChanged(nameof(ResumenBusqueda));
    }

    private protected abstract Task<PaginaSolicitudes<T>> BuscarAsync(int pagina, string texto, CancellationToken cancelar);
    protected abstract bool Equivalentes(IReadOnlyList<T> anterior, IReadOnlyList<T> nueva);
}
