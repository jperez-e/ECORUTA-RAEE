namespace ECORUTA_RAEE.Views;

internal static class CamposCuenta
{
    internal static void PrepararError(Label error)
    {
        error.Style = TarjetasDemo.Estilo("TextoVisual");
        error.SetAppThemeColor(Label.TextColorProperty, TarjetasDemo.ColorRecurso("ErrorColor"),
            TarjetasDemo.ColorRecurso("NightError"));
        error.IsVisible = !string.IsNullOrEmpty(error.Text);
        error.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == Label.TextProperty.PropertyName)
                error.IsVisible = !string.IsNullOrEmpty(error.Text);
        };
    }
}
