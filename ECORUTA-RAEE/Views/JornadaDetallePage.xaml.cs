using ECORUTA_RAEE.ViewModels;

namespace ECORUTA_RAEE.Views;

public partial class JornadaDetallePage : ContentPage, IQueryAttributable
{
    private readonly JornadaRecoleccionViewModel _viewModel;
    private bool _abriendoMapa;

    public JornadaDetallePage()
    {
        InitializeComponent();
        BindingContext = _viewModel = new JornadaRecoleccionViewModel();
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        query.TryGetValue("Zona", out var zona);
        query.TryGetValue("MunicipioId", out var municipio);
        query.TryGetValue("JornadaId", out var id);
        if (zona is string || municipio is string || id is int)
            _viewModel.Preparar(zona as string, id as int?, municipio as string);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.CargarPantallaAsync();
    }

    private async void DetalleSolicitud_Clicked(object? sender, EventArgs e)
    {
        if (_abriendoMapa || !_viewModel.PuedeInteractuar ||
            sender is not Button { CommandParameter: ECORUTA_RAEE.Models.SolicitudRecoleccion solicitud })
            return;

        _abriendoMapa = true;
        try { await Navigation.PushModalAsync(new ConsultaCiudadanaPage(solicitud.Id)); }
        finally { _abriendoMapa = false; }
    }

    private async void AbrirMapa_Clicked(object? sender, EventArgs e)
    {
        if (_abriendoMapa || !_viewModel.PuedeInteractuar || _viewModel.Jornada is not { } jornada)
            return;

        _abriendoMapa = true;
        try { await Navigation.PushModalAsync(new MapaJornadaPage(jornada.Id)); }
        finally { _abriendoMapa = false; }
    }
}
