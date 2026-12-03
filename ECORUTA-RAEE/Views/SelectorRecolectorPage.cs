using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

internal sealed class SelectorRecolectorPage : ContentPage
{
    private readonly CollectionView _lista = new() { SelectionMode = SelectionMode.Single, ItemSizingStrategy = ItemSizingStrategy.MeasureAllItems };
    private readonly SearchBar _buscar = new() { Placeholder = "Buscar recolector" };
    private readonly Label _resumen = Texto("Ningún recolector seleccionado");
    private readonly Label _aviso = Texto("");
    private readonly Editor _motivo = new() { Placeholder = "Motivo de reasignación", MaxLength = 300, AutoSize = EditorAutoSizeOption.TextChanges };
    private readonly Button _confirmar;
    private readonly IReadOnlyList<RecolectorDisponible> _opciones;
    private readonly Action<RecolectorDisponible>? _elegir;
    private readonly JornadaRecoleccion? _jornada;
    private bool _ocupada;

    internal SelectorRecolectorPage(IReadOnlyList<RecolectorDisponible> opciones, Action<RecolectorDisponible>? elegir = null,
        JornadaRecoleccion? jornada = null, RecolectorDisponible? seleccion = null)
    {
        _opciones = opciones.Where(r => r.Id != jornada?.Responsable?.RecolectorId).ToArray();
        _elegir = elegir;
        _jornada = jornada;
        bool reasignar = jornada?.Responsable is not null;
        Title = jornada is null ? "Recolector responsable" : reasignar ? "Reasignar recolector" : "Asignar recolector";
        Style = Estilo("CanvasVisual");
        _confirmar = Boton(jornada is null ? "Elegir recolector" : Title, ConfirmarAsync, true);
        _confirmar.IsEnabled = false;
        SemanticProperties.SetDescription(_buscar, "Buscar recolector activo por nombre");
        SemanticProperties.SetDescription(_motivo, "Motivo de reasignación");
        var cabecera = new VerticalStackLayout { Spacing = EspacioGrupo,
            Children =
            {
                JornadasVisuales.Encabezado("Equipo de recogida", "Elige una cuenta activa para esta jornada."),
                new EncabezadoSecundario(Title, () => _ocupada ? Task.CompletedTask : Navigation.PopModalAsync()),
                new MarcoCampo { Content = _buscar }
            } };
        if (jornada is not null)
            cabecera.Add(Tarjeta(
                new FilaInformacionVisual { Titulo = jornada.ZonaVisible, Descripcion = "Municipio de la jornada", Icono = "punto" },
                new FilaInformacionVisual { Titulo = jornada.FechaProgramada.ToString("dd/MM/yyyy"), Descripcion = "Fecha de recogida", Icono = "calendario" }));
        var pie = new VerticalStackLayout { Spacing = EspacioGrupo, Children = { Tarjeta(_resumen, _aviso) } };
        if (reasignar)
        {
            _motivo.MinimumHeightRequest = 48;
            pie.Add(Texto("Motivo de reasignación", "FieldLabel"));
            pie.Add(new MarcoCampo { Content = _motivo });
        }
        pie.Add(_confirmar);
        var contenido = new Grid { Padding = MargenPantalla, RowSpacing = EspacioGrupo,
            RowDefinitions = { new(GridLength.Auto), new(GridLength.Star), new(GridLength.Auto) } };
        contenido.Add(cabecera);
        contenido.Add(_lista, row: 1);
        contenido.Add(pie, row: 2);
        Content = JornadasVisuales.Fondo(contenido);
        _lista.ItemTemplate = new DataTemplate(() =>
        {
            var icono = Icono("persona", 30);
            icono.VerticalOptions = LayoutOptions.Center;
            var nombre = Texto("", "VisualLabelStrong");
            nombre.SetBinding(Label.TextProperty, nameof(RecolectorDisponible.Nombre));
            var carga = Texto("", "VisualCaption");
            carga.SetBinding(Label.TextProperty, new Binding(nameof(RecolectorDisponible.Jornadas), stringFormat: "{0} jornadas en esta fecha"));
            var detalle = new VerticalStackLayout { Spacing = 3, Children = { nombre, carga } };
            var fila = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) }, ColumnSpacing = 12 };
            fila.Add(icono, 0, 0);
            fila.Add(detalle, 1, 0);
            return Tarjeta(fila);
        });
        _lista.EmptyView = Texto("No hay recolectores activos que coincidan.");
        _buscar.TextChanged += (_, _) => Filtrar();
        _lista.SelectionChanged += (_, _) =>
        {
            var actual = _lista.SelectedItem as RecolectorDisponible;
            _resumen.Text = actual is null ? "Ningún recolector seleccionado" : $"Seleccionado: {actual.Etiqueta}";
            _confirmar.IsEnabled = actual is not null && !_ocupada;
        };
        Filtrar();
        if (seleccion is not null && _opciones.Contains(seleccion))
            _lista.SelectedItem = seleccion;
    }

    private void Filtrar()
    {
        var seleccionado = _lista.SelectedItem as RecolectorDisponible;
        var texto = _buscar.Text?.Trim() ?? "";
        var visibles = _opciones.Where(r => System.Globalization.CultureInfo.CurrentCulture.CompareInfo.IndexOf(
            r.Nombre, texto, System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0).ToArray();
        _lista.ItemsSource = visibles;
        _lista.SelectedItem = visibles.Contains(seleccionado!) ? seleccionado : null;
    }

    private async Task ConfirmarAsync()
    {
        if (_ocupada || _lista.SelectedItem is not RecolectorDisponible elegido)
            return;
        _ocupada = true;
        _confirmar.IsEnabled = false;
        try
        {
            if (_jornada is null)
            {
                _elegir?.Invoke(elegido);
                await Navigation.PopModalAsync();
                return;
            }
            var motivo = _motivo.Text?.Trim();
            var responsable = _jornada.Responsable;
            if (responsable is not null && string.IsNullOrWhiteSpace(motivo))
            {
                _aviso.Text = "Introduce el motivo de la reasignación.";
                _motivo.Focus();
                return;
            }
            if (!await DisplayAlertAsync(Title, $"Nuevo responsable: {elegido.Nombre}." +
                (elegido.Jornadas > 0 ? $" Ya tiene {elegido.Jornadas} jornada(s) para la misma fecha." : ""),
                "Confirmar", "Revisar"))
                return;
            bool guardado = false;
            var correcto = await ViewModels.OperacionBaseDatos.EjecutarAsync(async () =>
                guardado = await JornadaService.Instancia.AsignarRecolectorAsync(_jornada.Id, elegido.Id,
                    responsable?.Revision ?? 0, elegido.Jornadas, motivo));
            if (correcto && guardado)
                await Navigation.PopModalAsync();
            else
                _aviso.Text = "No se guardó. Cierra esta pantalla y vuelve a abrirla para actualizar la disponibilidad.";
        }
        finally
        {
            _ocupada = false;
            _confirmar.IsEnabled = _lista.SelectedItem is not null;
        }
    }
}
