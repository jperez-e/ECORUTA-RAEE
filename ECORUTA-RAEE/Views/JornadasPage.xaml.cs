using ECORUTA_RAEE.ViewModels;

namespace ECORUTA_RAEE.Views;

public partial class JornadasPage : ContentPage
{
    private readonly JornadasViewModel _viewModel;
    private double _posicion;

    public JornadasPage()
    {
        InitializeComponent();
        BindingContext = _viewModel = new JornadasViewModel();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.CargarPantallaAsync();
        if (_posicion > 0 && Listado.ScrollY != _posicion)
            await Listado.ScrollToAsync(0, _posicion, animated: false);
    }

    protected override void OnDisappearing()
    {
        _posicion = Listado.ScrollY;
        base.OnDisappearing();
    }

    private void Configurar_Clicked(object? sender, EventArgs e)
    {
        Umbrales.IsVisible = !Umbrales.IsVisible;
        Configurar.Text = Umbrales.IsVisible ? "Ocultar criterios de programación" : "Criterios de programación";
    }
}
