using System.Text;
using ECORUTA_RAEE.Models;

namespace ECORUTA_RAEE.Services;

// El selector inicia, cancela y publica las consultas en el hilo de interfaz.
internal sealed class SugerenciasDireccion(Func<TimeSpan, CancellationToken, Task>? esperar = null)
{
    private CancellationTokenSource? _vigente;
    private static readonly TimeSpan Debounce = TimeSpan.FromMilliseconds(700);

    internal static bool EsConsultaValida(string texto)
    {
        int utiles = 0;
        foreach (var caracter in texto.EnumerateRunes())
            if (Rune.IsLetterOrDigit(caracter))
                utiles++;
        return utiles >= 3 && !EsTelefono(texto);
    }

    internal static bool EsTelefono(string texto) =>
        (DatosContacto.TryNormalizarTelefono(texto, false, out var internacional) && internacional is not null) ||
        (DatosContacto.TryNormalizarTelefono(texto, true, out var dominicano) && dominicano is not null);

    internal async Task ConsultarAsync(string texto, bool explicita, CancellationToken vida,
        Func<string, CancellationToken, Task<BusquedaMapa>> buscar, Action iniciada, Action<BusquedaMapa> publicar)
    {
        Cancelar();
        if (!EsConsultaValida(texto))
            return;

        using var consulta = CancellationTokenSource.CreateLinkedTokenSource(vida);
        _vigente = consulta;
        try
        {
            if (!explicita)
                await (esperar?.Invoke(Debounce, consulta.Token) ?? Task.Delay(Debounce, consulta.Token));
            consulta.Token.ThrowIfCancellationRequested();
            iniciada();
            var respuesta = await buscar(texto, consulta.Token);
            if (ReferenceEquals(_vigente, consulta) && !consulta.IsCancellationRequested)
                publicar(respuesta);
        }
        catch (OperationCanceledException) when (consulta.IsCancellationRequested) { }
        finally
        {
            if (ReferenceEquals(_vigente, consulta))
                _vigente = null;
        }
    }

    internal void Cancelar()
    {
        var anterior = _vigente;
        _vigente = null;
        anterior?.Cancel();
    }
}
