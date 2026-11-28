using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ECORUTA_RAEE.Models;

namespace ECORUTA_RAEE.ViewModels;

public partial class EquipoBorradorViewModel : ObservableObject
{
    private readonly int _id;
    internal int IdPersistido => _id;
    private readonly Action<EquipoBorradorViewModel> _quitar;
    private (string Categoria, string Descripcion, string Cantidad, string Peso)? _antesDeEditar;

    internal EquipoBorradorViewModel(ResiduoElectronico? equipo, Action<EquipoBorradorViewModel> quitar)
    {
        _id = equipo?.Id ?? 0;
        _quitar = quitar;
        categoria = equipo?.Categoria ?? string.Empty;
        descripcion = equipo?.Descripcion ?? string.Empty;
        cantidadTexto = (equipo?.Cantidad ?? 1).ToString(CultureInfo.InvariantCulture);
        pesoTexto = equipo?.PesoEstimado.ToString("R", CultureInfo.InvariantCulture) ?? string.Empty;
        mostrandoEditor = equipo is null;
    }

    public ReadOnlyCollection<string> Categorias => DatosEquipo.Categorias;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Titulo))]
    private string categoria;

    [ObservableProperty]
    private string descripcion;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Resumen), nameof(PesoPromedio))]
    private string cantidadTexto;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Resumen), nameof(PesoPromedio))]
    private string pesoTexto;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EditorCerrado))]
    private bool mostrandoEditor;

    [ObservableProperty] private string errorCategoria = string.Empty;
    [ObservableProperty] private string errorDescripcion = string.Empty;
    [ObservableProperty] private string errorCantidad = string.Empty;
    [ObservableProperty] private string errorPeso = string.Empty;

    public string Titulo => string.IsNullOrWhiteSpace(Categoria) ? "Nuevo equipo" : Categoria;
    public string Resumen
    {
        get
        {
            int unidades = Unidades;
            return $"{unidades} {(unidades == 1 ? "unidad" : "unidades")} · {Peso:F2} kg";
        }
    }
    public string PesoPromedio => Unidades > 1 && Peso > 0
        ? $"Peso promedio por unidad: {Peso / Unidades:0.##} kg" : string.Empty;
    public bool EditorCerrado => !MostrandoEditor;
    internal int Unidades
    {
        get
        {
            int valor = DatosEquipo.LeerCantidad(CantidadTexto);
            return DatosEquipo.ErrorCantidad(valor).Length == 0 ? valor : 0;
        }
    }
    internal double Peso
    {
        get
        {
            double valor = DatosEquipo.LeerPeso(PesoTexto);
            return DatosEquipo.ErrorPeso(valor).Length == 0 ? valor : 0;
        }
    }

    partial void OnCategoriaChanged(string value) => ErrorCategoria = string.Empty;
    partial void OnDescripcionChanged(string value) => ErrorDescripcion = string.Empty;
    partial void OnCantidadTextoChanged(string value) => ErrorCantidad = string.Empty;
    partial void OnPesoTextoChanged(string value) => ErrorPeso = string.Empty;

    [RelayCommand]
    private void Editar()
    {
        if (MostrandoEditor)
            return;
        _antesDeEditar = (Categoria, Descripcion, CantidadTexto, PesoTexto);
        MostrandoEditor = true;
    }

    [RelayCommand]
    private void Aplicar()
    {
        if (Validar() is null)
            return;
        _antesDeEditar = null;
        MostrandoEditor = false;
    }

    [RelayCommand]
    private void CancelarEdicion()
    {
        if (_antesDeEditar is { } anterior)
        {
            (Categoria, Descripcion, CantidadTexto, PesoTexto) = anterior;
            _antesDeEditar = null;
            ErrorCategoria = ErrorDescripcion = ErrorCantidad = ErrorPeso = string.Empty;
            MostrandoEditor = false;
        }
        else
            _quitar(this);
    }

    [RelayCommand]
    private void Quitar() => _quitar(this);

    internal ResiduoElectronico? Validar()
    {
        string detalle = (Descripcion ?? string.Empty).Trim();
        ErrorCategoria = DatosEquipo.ErrorCategoria(Categoria);
        ErrorDescripcion = DatosEquipo.ErrorDescripcion(detalle);
        ErrorCantidad = DatosEquipo.ErrorCantidad(Unidades);
        ErrorPeso = DatosEquipo.ErrorPeso(Peso);
        if (ErrorCategoria.Length + ErrorDescripcion.Length + ErrorCantidad.Length + ErrorPeso.Length > 0)
        {
            Editar();
            return null;
        }

        return new ResiduoElectronico
        {
            Id = _id, Categoria = Categoria.Trim(), Descripcion = detalle,
            Cantidad = Unidades, PesoEstimado = Peso
        };
    }
}
