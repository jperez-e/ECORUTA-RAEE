using ECORUTA_RAEE.ViewModels;

namespace ECORUTA_RAEE.Views;

public partial class ResiduosPage : ContentPage
{
    private readonly ResiduosViewModel _viewModel;
    private int? _inicioVisible;

    public ResiduosPage()
    {
        InitializeComponent();
        BindingContext = _viewModel = new ResiduosViewModel();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        int? id = _inicioVisible;
        if (await OperacionBaseDatos.EjecutarAsync(_viewModel.CargarResiduosAsync) &&
            id.HasValue && _viewModel.Residuos.FirstOrDefault(r => r.Id == id.Value) is { } fila)
            Listado.ScrollTo(fila, position: ScrollToPosition.Start, animate: false);
    }

    private void Listado_Scrolled(object? sender, ItemsViewScrolledEventArgs e)
    {
        if (e.FirstVisibleItemIndex >= 0 && e.FirstVisibleItemIndex < _viewModel.Residuos.Count)
            _inicioVisible = _viewModel.Residuos[e.FirstVisibleItemIndex].Id;
    }
}
