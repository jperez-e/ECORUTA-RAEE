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
        Content = new ScrollView { Content = _contenido };
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        var usuario = Autenticacion.Instancia.Actual;
        if (usuario == _mostrada && _contenido.Children.Count > 0)
            return;

        _mostrada = usuario;
        _contenido.Children.Clear();
        if (usuario is null)
            _contenido.Add(Tarjeta(Texto("La sesión ha vencido.")));
        else
        {
            var iniciales = Texto(Iniciales(usuario.Nombre), "TituloVisual");
            iniciales.HorizontalTextAlignment = TextAlignment.Center;
            iniciales.VerticalTextAlignment = TextAlignment.Center;
            var avatar = new Border
            {
                WidthRequest = 72, HeightRequest = 72, StrokeThickness = 0, HorizontalOptions = LayoutOptions.Center,
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 36 },
                Content = iniciales
            };
            avatar.SetAppThemeColor(BackgroundColorProperty, ColorRecurso("SuccessBackground"), ColorRecurso("NightSurface"));
            var nombre = Texto(usuario.Nombre, "HeroTitle");
            nombre.HorizontalTextAlignment = TextAlignment.Center;
            SemanticProperties.SetHeadingLevel(nombre, SemanticHeadingLevel.Level1);
            var rol = Texto(usuario.Rol.ToString(), "HeroSupporting");
            rol.HorizontalTextAlignment = TextAlignment.Center;
            _contenido.Add(new Border
            {
                Style = Estilo("CabeceraVisual"),
                Content = new VerticalStackLayout { Spacing = 8, Children = { avatar, nombre, rol } }
            });

            var editar = Boton("Editar información personal", () => AbrirAsync());
            editar.ImageSource = "ui_persona.png";
            editar.LineBreakMode = LineBreakMode.WordWrap;
            _contenido.Add(Tarjeta(Texto("Información personal", "TituloVisual"),
                Fila("persona", "Nombre completo", usuario.Nombre),
                Fila("correo", "Correo electrónico", usuario.Correo),
                Fila("telefono", "Teléfono", Autenticacion.TieneTelefonoValido(usuario.Telefono)
                    ? usuario.Telefono! : "Sin teléfono válido registrado"), editar));

            var cambiar = Boton("Cambiar contraseña", () => AbrirAsync(cambiarClave: true));
            cambiar.ImageSource = "ui_seguridad.png";
            _contenido.Add(Tarjeta(Texto("Seguridad", "TituloVisual"), cambiar));
        }
        _contenido.Add(Boton("Acerca de EcoRuta-RAEE", () => Navigation.PushModalAsync(new AcercaDePage())));
        var salir = Boton("Cerrar sesión", _salir);
        salir.Style = Estilo("DangerButton");
        _contenido.Add(salir);
    }

    private Task AbrirAsync(bool cambiarClave = false) =>
        Autenticacion.Instancia.Actual is { } vigente && vigente.Id == _mostrada?.Id
            ? Navigation.PushModalAsync(new PerfilFormPage(vigente, cambiarClave)) : Task.CompletedTask;

    private static Grid Fila(string icono, string etiqueta, string valor)
    {
        var fila = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) },
            ColumnSpacing = 12, Padding = new Thickness(0, 6) };
        var imagen = Icono(icono, 20);
        imagen.VerticalOptions = LayoutOptions.Center;
        fila.Add(imagen);
        fila.Add(new VerticalStackLayout { Spacing = 3, Children = { Texto(etiqueta, "FieldLabel"), Texto(valor) } }, 1);
        return fila;
    }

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
