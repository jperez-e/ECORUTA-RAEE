using ECORUTA_RAEE.Models;
using static ECORUTA_RAEE.Views.DisenoVisual;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

public sealed class ResumenEquiposVisual : ContentView
{
    public static readonly BindableProperty EtiquetaRegistrosProperty = Propiedad<ResumenEquiposVisual, string>(
        nameof(EtiquetaRegistros), "Registros de equipo", (v, n) => v._registros.Etiqueta = n);
    public string EtiquetaRegistros { get => (string)GetValue(EtiquetaRegistrosProperty); set => SetValue(EtiquetaRegistrosProperty, value); }
    public static readonly BindableProperty RegistrosProperty = Propiedad<ResumenEquiposVisual, int>(
        nameof(Registros), 0, (v, n) => v._registros.Valor = n);
    public static readonly BindableProperty UnidadesProperty = Propiedad<ResumenEquiposVisual, long>(
        nameof(Unidades), 0, (v, n) => v._unidades.Valor = n);
    public static readonly BindableProperty PesoProperty = Propiedad<ResumenEquiposVisual, double>(
        nameof(Peso), 0, (v, n) => v._peso.Valor = $"{n:0.##} kg");

    public int Registros { get => (int)GetValue(RegistrosProperty); set => SetValue(RegistrosProperty, value); }
    public long Unidades { get => (long)GetValue(UnidadesProperty); set => SetValue(UnidadesProperty, value); }
    public double Peso { get => (double)GetValue(PesoProperty); set => SetValue(PesoProperty, value); }

    private readonly MetricaVisual _registros = Metrica("Registros de equipo", "panel", 0);
    private readonly MetricaVisual _unidades = Metrica("Unidades físicas", "equipo", 0);
    private readonly MetricaVisual _peso = Metrica("Peso estimado", "peso", "0 kg", "violeta");

    public ResumenEquiposVisual() => Content = Distribuir(3, _registros, _unidades, _peso);
}

public sealed class FilaEquipoVisual : ContentView
{
    public static readonly BindableProperty CategoriaProperty = Propiedad<FilaEquipoVisual, string>(
        nameof(Categoria), "", (v, n) => v._fila.Icono = IconoCategoria(n));
    public static readonly BindableProperty TituloProperty = Propiedad<FilaEquipoVisual, string>(
        nameof(Titulo), "", (v, n) => v._fila.Titulo = n);
    public static readonly BindableProperty DescripcionProperty = Propiedad<FilaEquipoVisual, string>(
        nameof(Descripcion), "", (v, n) => v.Actualizar());
    public static readonly BindableProperty MedidasProperty = Propiedad<FilaEquipoVisual, string>(
        nameof(Medidas), "", (v, n) => v.Actualizar());

    public string Categoria { get => (string)GetValue(CategoriaProperty); set => SetValue(CategoriaProperty, value); }
    public string Titulo { get => (string)GetValue(TituloProperty); set => SetValue(TituloProperty, value); }
    public string Descripcion { get => (string)GetValue(DescripcionProperty); set => SetValue(DescripcionProperty, value); }
    public string Medidas { get => (string)GetValue(MedidasProperty); set => SetValue(MedidasProperty, value); }

    private readonly FilaInformacionVisual _fila = new() { Icono = "equipo" };
    public FilaEquipoVisual() => Content = _fila;

    private void Actualizar() => _fila.Descripcion = string.Join(" · ",
        new[] { Descripcion, Medidas }.Where(s => !string.IsNullOrWhiteSpace(s)));

    internal static FilaEquipoVisual Crear(ResiduoElectronico equipo) => new()
    {
        Categoria = equipo.Categoria, Titulo = equipo.Categoria, Descripcion = equipo.Descripcion, Medidas = equipo.MedidasVisibles
    };

    private static string IconoCategoria(string? categoria) => categoria?.Trim().ToUpperInvariant() switch
    {
        "COMPUTADORA" or "MONITOR" or "TELEVISOR" => "pantalla",
        "CELULAR" or "TABLET" => "dispositivo",
        "IMPRESORA" => "impresora",
        _ => "equipo"
    };
}
