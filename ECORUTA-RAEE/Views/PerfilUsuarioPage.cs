using System.Globalization;
using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

internal sealed class PerfilUsuarioPage : ContentPage
{
    private readonly Func<Task> _salir;
    private readonly VerticalStackLayout _contenido = new() { Padding = MargenPantalla, Spacing = EspacioGrupo };
    private IdentidadUsuario? _mostrada;

    internal PerfilUsuarioPage(Func<Task> salir)
    {
        _salir = salir;
        Title = "Mi perfil";
        Style = Estilo("CanvasVisual");
        Content = JornadasVisuales.Fondo(new ScrollView { Content = _contenido });
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        var usuario = Autenticacion.Instancia.Actual;
        if (usuario == _mostrada && _contenido.Children.Count > 0)
            return;

        _mostrada = usuario;
        _contenido.Children.Clear();
        _contenido.Add(new Border { Style = Estilo("CabeceraVisual"),
            Content = new VerticalStackLayout
            {
                Spacing = 5,
                Children = { Texto("Tu cuenta EcoRuta", "HeroTitle"), Texto("Perfil, seguridad y preferencias", "HeroSupporting") }
            } });
        if (usuario is null)
            _contenido.Add(Tarjeta(Texto("La sesión ha vencido.")));
        else
        {
            var iniciales = Texto(Iniciales(usuario.Nombre), "TituloVisual");
            iniciales.HorizontalTextAlignment = TextAlignment.Center;
            iniciales.VerticalTextAlignment = TextAlignment.Center;
            var avatar = new Border
            {
                MinimumWidthRequest = 56, MinimumHeightRequest = 56, Padding = new Thickness(8),
                StrokeThickness = 0, VerticalOptions = LayoutOptions.Center,
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 18 },
                Content = iniciales
            };
            AutomationProperties.SetIsInAccessibleTree(avatar, false);
            avatar.SetAppThemeColor(BackgroundColorProperty, ColorRecurso("SuccessBackground"), ColorRecurso("NightRaised"));
            var nombre = Texto(usuario.Nombre, "PageTitle");
            SemanticProperties.SetHeadingLevel(nombre, SemanticHeadingLevel.Level1);
            var rol = new Border
            {
                Padding = new Thickness(10, 4), StrokeThickness = 0,
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
                Content = Texto(usuario.Rol.ToString(), "VisualLabelStrong")
            };
            rol.SetAppThemeColor(BackgroundColorProperty, ColorRecurso("SuccessBackground"), ColorRecurso("NightRaised"));
            ((Label)rol.Content).SetAppThemeColor(Label.TextColorProperty, ColorRecurso("PrimaryGreen"), ColorRecurso("NightGreen"));
            var identidad = new VerticalStackLayout { Spacing = 8, Children = { nombre, rol } };
            var resumen = Tarjeta(DisenoVisual.Fila(avatar, identidad));
            resumen.Style = Estilo("ElevatedCard");
            _contenido.Add(resumen);

            var editar = Boton("Editar información personal", () => AbrirAsync());
            editar.ImageSource = "ui_editar.png";
            editar.LineBreakMode = LineBreakMode.WordWrap;
            _contenido.Add(Tarjeta(new EncabezadoSeccionVisual { Titulo = "Información de contacto" },
                Fila("persona", "Nombre completo", usuario.Nombre),
                Fila("correo", "Correo electrónico", usuario.Correo),
                Fila("telefono", "Teléfono", Autenticacion.TieneTelefonoValido(usuario.Telefono)
                    ? usuario.Telefono! : "Sin teléfono válido registrado"), editar));

            var cambiar = Boton("Cambiar contraseña", () => AbrirAsync(cambiarClave: true));
            cambiar.ImageSource = "ui_seguridad.png";
            _contenido.Add(Tarjeta(new EncabezadoSeccionVisual { Titulo = "Seguridad de la cuenta" }, cambiar));
        }
        var acerca = Boton("Acerca de EcoRuta-RAEE", () => Navigation.PushModalAsync(new AcercaDePage()));
        acerca.ImageSource = "ui_informacion.png";
        _contenido.Add(Tarjeta(acerca));
        var salir = Boton("Cerrar sesión", _salir);
        salir.Style = Estilo("DangerButton");
        _contenido.Add(salir);
    }

    private Task AbrirAsync(bool cambiarClave = false) =>
        Autenticacion.Instancia.Actual is { } vigente && vigente.Id == _mostrada?.Id
            ? Navigation.PushModalAsync(new PerfilFormPage(vigente, cambiarClave)) : Task.CompletedTask;

    private static FilaInformacionVisual Fila(string icono, string etiqueta, string valor) => new()
    {
        Icono = icono, Titulo = etiqueta, Descripcion = valor
    };

    private static string Iniciales(string nombre)
    {
        var partes = nombre.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return partes.Length switch
        {
            0 => "?",
            1 => StringInfo.GetNextTextElement(partes[0]).ToUpperInvariant(),
            _ => (StringInfo.GetNextTextElement(partes[0]) + StringInfo.GetNextTextElement(partes[^1])).ToUpperInvariant()
        };
    }
}
