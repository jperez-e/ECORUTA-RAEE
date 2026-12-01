using ECORUTA_RAEE.Models;
using System.Text.Json;
using ECORUTA_RAEE.Services;
using ECORUTA_RAEE.ViewModels;

namespace ECORUTA_RAEE.Views;

public partial class SolicitudFormPage : ContentPage, IQueryAttributable, IFormularioDemostracion
{
    private readonly SolicitudFormViewModel _viewModel;
    private int? _solicitudId;
    private bool _cargando;
    private bool _abriendoModal;
    private string? _original;
    private bool _edicionDenegada;

    internal bool AbriendoModalAuxiliar => _abriendoModal;

    bool IFormularioDemostracion.Ocupado => _viewModel.Guardando || _viewModel.EliminarCommand.IsRunning;
    bool IFormularioDemostracion.HayBorrador => _original is not null && _original != Capturar();
    bool IFormularioDemostracion.SalidaConfirmada => _viewModel.SalidaConfirmada;

    public SolicitudFormPage()
    {
        InitializeComponent();
        BindingContext = _viewModel = new SolicitudFormViewModel
        {
            PermitirCoordenadasAvanzadas = Autenticacion.Instancia.Actual?.Rol == RolUsuario.Gestor
        };
        _viewModel.VolverAPortada = Autenticacion.Instancia.Actual?.Rol == RolUsuario.Ciudadano;
        CamposTerritorio.Usar(_viewModel.Territorio);
        if (_viewModel.VolverAPortada)
            _viewModel.MostrarConfirmacionCiudadana = fila =>
                Shell.Current.Navigation.PushModalAsync(new ConsultaCiudadanaPage(fila, confirmacion: true));
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (Autenticacion.Instancia.Actual?.Rol != RolUsuario.Gestor &&
            (query.ContainsKey("SolicitudId") || query.ContainsKey("VolverAJornada")))
        {
            _edicionDenegada = true;
            return;
        }
        if (query.TryGetValue("SolicitudId", out var valor) && valor is int solicitudId)
            _solicitudId = solicitudId;
        if (Autenticacion.Instancia.Actual?.Rol == RolUsuario.Gestor &&
            query.TryGetValue("VolverAListadoGestion", out var volverListado) && volverListado is true)
            _viewModel.VolverAListadoGestion = true;
        if (query.TryGetValue("VolverAJornada", out var volver) && volver is true)
            _viewModel.VolverAJornada = true;
    }

    protected override bool OnBackButtonPressed() =>
        _viewModel.Guardando || base.OnBackButtonPressed();

    private async void AbrirMapa_Clicked(object? sender, EventArgs e)
    {
        if (_abriendoModal || !_viewModel.FormularioDisponible ||
            _viewModel.GuardarCommand.IsRunning || _viewModel.EliminarCommand.IsRunning)
            return;

        _abriendoModal = true;
        try
        {
            await Navigation.PushModalAsync(new SelectorUbicacionPage(
                _viewModel.ObtenerPuntoRecogida(), _viewModel.Territorio.ContextoMapa, _viewModel.PuedeCambiarZona,
                (punto, sugerencia) =>
                {
                    if (sugerencia is not null && _viewModel.PuedeCambiarZona)
                        _viewModel.Territorio.AplicarSugerencia(sugerencia);
                    _viewModel.AplicarPuntoRecogida(punto);
                }, _viewModel.EsTerritorioHistorico ? _viewModel.ZonaResumen : null));
        }
        catch (Exception ex) when (ex is InvalidOperationException or SQLite.SQLiteException or IOException)
        {
            await DisplayAlertAsync("Mapa no disponible", "Puedes continuar con la dirección de referencia.", "Aceptar");
        }
        finally
        {
            _abriendoModal = false;
        }
    }

    private async Task IrAAsync(VisualElement campo, bool enfocar = false)
    {
        await FormularioScroll.ScrollToAsync(campo, ScrollToPosition.Start, true);
        if (enfocar && campo is Entry or Editor or Picker)
            campo.Focus();
    }

    private async void CambiarUbicacion_Clicked(object? sender, EventArgs e) => await IrAAsync(CamposTerritorio);
    private async void CambiarEquipos_Clicked(object? sender, EventArgs e) => await IrAAsync(SeccionEquipos);

    private async void Guardar_Clicked(object? sender, EventArgs e)
    {
        var guardar = _viewModel.GuardarCommand;
        if (_abriendoModal || guardar.IsRunning || !guardar.CanExecute(null))
            return;

        await guardar.ExecuteAsync(null);
        if (_viewModel.SalidaConfirmada)
            return;
        if (_viewModel.TelefonoCuentaRequerido)
        {
            _abriendoModal = true;
            try { await NavegacionCuenta.SolicitarTelefonoAsync(this); }
            finally { _abriendoModal = false; }
            return;
        }

        VisualElement? campo =
            _viewModel.ErrorNombreContacto.Length > 0 ? CampoNombre :
            _viewModel.ErrorTelefonoContacto.Length > 0 ? CampoTelefono :
            CamposTerritorio.PrimerCampoConError ?? (
            _viewModel.TieneErrorZona ? CamposTerritorio :
            _viewModel.TieneErrorDireccion ? CampoReferencia :
            _viewModel.TieneErrorLatitud ? CampoLatitud :
            _viewModel.TieneErrorLongitud ? CampoLongitud :
            _viewModel.ErrorEquipos.Length > 0 ? BuscarErrorEquipo() :
            _viewModel.TieneErrorPeso ? CampoPesoManual :
            _viewModel.TieneErrorCodigo ? CampoCodigo :
            _viewModel.RevisarPuntoTerritorial ? AccionMapa : null);
        if (campo is not null)
            await IrAAsync(campo, true);
    }

    private VisualElement BuscarErrorEquipo()
    {
        var fila = _viewModel.Equipos.FirstOrDefault(e => e.ErrorCategoria.Length + e.ErrorDescripcion.Length +
            e.ErrorCantidad.Length + e.ErrorPeso.Length > 0);
        if (fila is null)
            return AgregarEquipo;
        string campo = fila.ErrorCategoria.Length > 0 ? "Categoría del equipo"
            : fila.ErrorDescripcion.Length > 0 ? "Descripción del equipo"
            : fila.ErrorCantidad.Length > 0 ? "Cantidad de equipos" : "Peso total del registro en kilogramos";
        return SeccionEquipos.GetVisualTreeDescendants().OfType<VisualElement>().FirstOrDefault(
            vista => ReferenceEquals(vista.BindingContext, fila) && SemanticProperties.GetDescription(vista) == campo)
            ?? SeccionEquipos;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_edicionDenegada || Autenticacion.Instancia.Actual?.Rol == RolUsuario.Recolector)
        {
            Content = TarjetasDemo.Texto("Este perfil no puede abrir este formulario.");
            return;
        }
        if (_cargando || _viewModel.FormularioDisponible)
            return;

        _cargando = true;
        try
        {
            await OperacionBaseDatos.EjecutarAsync(async () =>
            {
                if (_solicitudId is int id)
                {
                    _viewModel.FormularioDisponible = await _viewModel.CargarParaEditarAsync(id);
                }
                else
                {
                    await ServicioTerritorial.Instancia.CargarAsync();
                    _viewModel.PrepararNuevaSolicitud();
                    _viewModel.FormularioDisponible = true;
                }
                if (_viewModel.FormularioDisponible)
                    _original = Capturar();
            });
        }
        finally
        {
            _cargando = false;
        }
    }

    private string Capturar() => JsonSerializer.Serialize(new
    {
        _viewModel.ZonaSeleccionada, _viewModel.SectorOtraZona,
        ProvinciaTerritorial = _viewModel.Territorio.Provincia?.Id, MunicipioTerritorial = _viewModel.Territorio.Municipio?.Id,
        DistritoMunicipal = _viewModel.Territorio.Distrito?.Id, SectorLocalidad = _viewModel.Territorio.Sector,
        _viewModel.NombreContacto, _viewModel.TelefonoContacto, _viewModel.PrefijoContacto,
        _viewModel.DireccionReferencia, _viewModel.LatitudTexto, _viewModel.LongitudTexto,
        _viewModel.PersonalizarCodigo, _viewModel.CodigoTexto, _viewModel.PesoTexto,
        Equipos = _viewModel.Equipos.Select(e => new { e.IdPersistido, e.Categoria, e.Descripcion, e.CantidadTexto, e.PesoTexto })
    });
}
