// L06 · salida estructurada: RunAsync<T> devuelve un objeto, no un texto que hay que adivinar.
using System.ComponentModel;
using AgentesRapido.Simulados;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;  // AsAIAgent extiende IChatClient

namespace AgentesRapido.Lecciones;

[Description("Un ticket de soporte clasificado")]
public sealed record Ticket(
    [property: Description("accesos, envios o pagos")] string Tema,
    [property: Description("true si el cliente no puede comprar o pagar")] bool Urgente,
    [property: Description("Un resumen de una línea")] string Resumen);

public static class L06_SalidaEstructurada
{
    public static async Task EjecutarAsync(CancellationToken ct)
    {
        Consola.Leccion(6, "Salida estructurada", "RunAsync<T> le pide al modelo JSON con el esquema de T y lo deserializa. Tu código recibe un Ticket.");
        var modelo = new ModeloSimulado(responder: t => t.PideJson
            ? ModeloSimulado.Json(new Ticket("pagos", t.Ultimo.Contains("no puedo pagar"), "El cobro con tarjeta falla al confirmar."))
            : "(texto libre)");
        var clasificador = modelo.AsAIAgent(instructions: "Clasifica el mensaje del cliente.", name: "Clasificador");

        Consola.Paso("RunAsync<Ticket>");
        AgentResponse<Ticket> r = await clasificador.RunAsync<Ticket>("Hola, no puedo pagar, la tarjeta da error al confirmar", cancellationToken: ct);
        Ticket ticket = r.Result;
        Consola.Ok($"Tema={ticket.Tema} · Urgente={ticket.Urgente} · «{ticket.Resumen}»");
        Consola.Info($"Lo que llegó del modelo: {r.Text}");

        Consola.Paso("Lo que el agente le pidió al modelo");
        Consola.Info("ChatOptions.ResponseFormat = JSON con el esquema de Ticket (las [Description] van dentro del esquema).");

        Consola.Recuerda(
            "Un clasificador que devuelve un tipo es la pieza que conecta un agente con un workflow (lección 9).",
            "Valida igual: un modelo puede devolver un JSON válido con un valor absurdo.",
            "Si el modelo no soporta JSON con esquema, falla la deserialización: atrápala y reintenta o degrada.");
    }
}
