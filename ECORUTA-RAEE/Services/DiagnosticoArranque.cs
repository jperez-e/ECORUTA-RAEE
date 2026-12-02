namespace ECORUTA_RAEE.Services;

internal sealed class DiagnosticoArranque
{
    private static int _secuencia;
    private readonly int _id = Interlocked.Increment(ref _secuencia);
    private volatile string _etapa = "inicio";

    internal void Etapa(string etapa)
    {
        _etapa = etapa;
        Escribir($"intento={_id} etapa={etapa}");
    }

    internal void RegistrarError(Exception error)
    {
        var causa = error.GetBaseException();
        var sqlite = causa is SQLite.SQLiteException fallo ? $" sqlite={(int)fallo.Result}" : "";
        Escribir($"intento={_id} etapa={_etapa} error={error.GetType().Name} causa={causa.GetType().Name} hresult=0x{causa.HResult:X8}{sqlite}");
    }

    private static void Escribir(string evento)
    {
#if ANDROID
        Android.Util.Log.Info("EcoRuta.Arranque", evento);
#else
        System.Diagnostics.Debug.WriteLine(evento, "EcoRuta.Arranque");
#endif
    }
}
