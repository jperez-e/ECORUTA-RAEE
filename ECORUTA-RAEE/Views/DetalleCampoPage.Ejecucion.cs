using ECORUTA_RAEE.Models;
using ECORUTA_RAEE.Services;
using ECORUTA_RAEE.ViewModels;
using static ECORUTA_RAEE.Views.TarjetasDemo;

namespace ECORUTA_RAEE.Views;

internal sealed partial class DetalleCampoPage
{
    private void AgregarAccionesJornada(VerticalStackLayout contenido, ConsultaCampo consulta)
    {
        if (consulta.Resumen.Estado == JornadaRecoleccion.Programada)
            contenido.Add(Boton("Iniciar jornada", () => CambiarJornadaAsync(iniciar: true), true));
        else if (consulta.Resumen.Estado == JornadaRecoleccion.EnCurso)
        {
            if (consulta.Pendientes > 0)
                contenido.Add(Boton("Continuar recogida", AbrirPendienteAsync, true));
            var fin = Boton("Finalizar jornada", () => CambiarJornadaAsync(iniciar: false), consulta.Pendientes == 0);
            fin.IsEnabled = consulta.Pendientes == 0;
            contenido.Add(fin);
            if (consulta.Pendientes > 0)
                contenido.Add(Texto($"Faltan {consulta.Pendientes} de {consulta.Paradas.Count} paradas por atender.", "VisualCaption"));
        }
    }

    private async Task AbrirPendienteAsync()
    {
        int? pendiente = null;
        await EjecutarConConsultaAsync(consulta =>
        {
            if (consulta.Resumen.Estado == JornadaRecoleccion.EnCurso)
                pendiente = consulta.SiguientePendiente;
            return Task.CompletedTask;
        });
        if (pendiente is not int id)
            return;
        if (_vm.SolicitudId is null && _vm.Vista is { } vista)
            await Navigation.PushModalAsync(new DetalleCampoPage(vista.Resumen.Id, id));
        else
        {
            _vm.Seleccionar(id);
            await EjecutarConConsultaAsync(conservarPosicion: false);
        }
    }

    private Task CambiarJornadaAsync(bool iniciar) => EjecutarResultadoAsync(async consulta =>
    {
        int? actorId = Autenticacion.Instancia.Actual?.Id;
        var j = consulta.Resumen;
        var inicio = j.InicioUtc is long ticks ? new DateTime(ticks, DateTimeKind.Utc) : DateTime.UtcNow;
        bool permitido = iniciar ? j.Estado == JornadaRecoleccion.Programada :
            j.Estado == JornadaRecoleccion.EnCurso && consulta.Pendientes == 0;
        if (!permitido)
            return null;
        string titulo = iniciar ? "Iniciar jornada" : "Finalizar jornada";
        string orden = consulta.OrdenVigente ? j.EstadoOrden : "Orden alternativo por fecha de registro.";
        string advertencia = j.Fecha.Date != DateTime.Today ? "\nLa fecha de hoy difiere de la programada." : "";
        var duracion = DateTime.UtcNow - inicio;
        string resumen = iniciar
            ? $"{j.ZonaVisible} · {j.Fecha:dd/MM/yyyy}\nResponsable: {j.Recolector}\n{j.ParadasVisibles} · {ParadaCampo.UnidadesVisibles(j.Unidades)} · {j.Peso:0.##} kg estimados\n{orden}{advertencia}"
            : $"{j.ParadasVisibles} · {consulta.Recogidas} recogidas y {consulta.Incidencias} incidencias\n" +
              $"Inicio: {inicio.ToLocalTime():g} · Duración: {Math.Max(0, (int)duracion.TotalMinutes)} min\n" +
              $"{consulta.Resultados.Values.Count(r => r.EstadoSeguimiento == "Recogida pendiente de confirmación")} recogidas pendientes de confirmación ciudadana.";
        if (!await DisplayAlertAsync(titulo, resumen, "Confirmar", "Volver"))
            return null;
        if (!MismaCuenta(actorId))
            return null;
        return iniciar ? await JornadaService.Instancia.IniciarAsync(j.Id) : await JornadaService.Instancia.FinalizarAsync(j.Id);
    });

    private Task RegistrarParadaAsync(int id, bool incidencia) => EjecutarResultadoAsync(async consulta =>
    {
        int? actorId = Autenticacion.Instancia.Actual?.Id;
        int indice = consulta.Indice(id);
        if (consulta.Resumen.Estado != JornadaRecoleccion.EnCurso || consulta.Resultados.ContainsKey(id) || indice < 0)
            return null;
        var codigo = consulta.Paradas[indice].Solicitud.CodigoSolicitud;
        string? motivo = null;
        string? nota = null;
        if (incidencia)
        {
            motivo = await DisplayActionSheetAsync("Motivo de la incidencia", "Cancelar", null, JornadaService.MotivosIncidencia.ToArray());
            if (motivo is null || !JornadaService.MotivosIncidencia.Contains(motivo))
                return null;
            nota = await DisplayPromptAsync("Observaciones", motivo == "Otro motivo" ? "Describe el motivo." : "Observaciones opcionales.",
                "Continuar", "Cancelar", maxLength: 500);
            if (nota is null)
                return null;
            if (motivo == "Otro motivo" && string.IsNullOrWhiteSpace(nota))
            {
                MostrarAviso("Describe el motivo para poder registrar la incidencia.");
                return null;
            }
        }
        string texto = incidencia ? $"{codigo} · {motivo}\nLa parada quedará atendida con una incidencia."
            : $"{codigo}\n{string.Join("\n", consulta.Equipos.Select(e => $"{e.Cantidad} × {e.Categoria} · {e.Descripcion}"))}\n" +
              "Se registrará el resultado de campo. El peso sigue siendo estimado y la confirmación del ciudadano queda pendiente.";
        if (!await DisplayAlertAsync(incidencia ? "Registrar incidencia" : "Registrar recogida", texto, "Confirmar", "Volver"))
            return null;
        if (!MismaCuenta(actorId))
            return null;
        return await JornadaService.Instancia.RegistrarResultadoAsync(consulta.Resumen.Id, id, motivo, nota);
    });

    private bool MismaCuenta(int? id) => _visible && id.HasValue &&
        Autenticacion.Instancia.Actual is { Rol: RolUsuario.Recolector } actor && actor.Id == id;

    private async Task EjecutarResultadoAsync(Func<ConsultaCampo, Task<bool?>> operacion)
    {
        bool? aplicado = null;
        await EjecutarConConsultaAsync(async vigente =>
            await OperacionBaseDatos.EjecutarAsync(async () => aplicado = await operacion(vigente)));
        if (!aplicado.HasValue)
            return;
        await EjecutarConConsultaAsync();
        if (!aplicado.Value)
            MostrarAviso("No se guardó el cambio. Revisa el estado, tu asignación y si tienes otra jornada en curso.");
    }
}
