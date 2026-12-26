// L09 · workflows: pasos explícitos en un grafo, cuando el camino se conoce de antemano.
using Microsoft.Agents.AI.Workflows;

namespace AgentesRapido.Lecciones;

/// <summary>Un ejecutor: recibe un mensaje, hace un trabajo y devuelve otro. Lo que devuelve viaja por las aristas.</summary>
public sealed class Normalizar() : Executor<string, string>("normalizar")
{
    public override ValueTask<string> HandleAsync(string mensaje, IWorkflowContext context, CancellationToken cancellationToken = default)
        => ValueTask.FromResult(mensaje.Trim().ToLowerInvariant());
}

/// <summary>Clasificar con reglas: si una función lo resuelve, no hace falta un modelo (ni su latencia, ni su costo).</summary>
public sealed class Clasificar() : Executor<string, Ticket>("clasificar")
{
    public override ValueTask<Ticket> HandleAsync(string texto, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        var tema = texto.Contains("pag") || texto.Contains("tarjeta") ? "pagos" : texto.Contains("envío") || texto.Contains("envio") ? "envios" : "accesos";
        var urgente = texto.Contains("no puedo");
        return ValueTask.FromResult(new Ticket(tema, urgente, texto.Length <= 40 ? texto : texto[..40] + "…"));
    }
}

/// <summary>
/// Un ejecutor final. Lo que devuelve es la salida del workflow porque el builder lo marca con WithOutputFrom.
/// (Un Executor&lt;Ticket&gt; sin TOutput no declara tipos de salida: si llamara a YieldOutputAsync, el motor lo rechazaría.)
/// </summary>
public sealed class Atender(string id, string cola) : Executor<Ticket, string>(id)
{
    public override ValueTask<string> HandleAsync(Ticket ticket, IWorkflowContext context, CancellationToken cancellationToken = default)
        => ValueTask.FromResult($"{cola} ← [{ticket.Tema}] {ticket.Resumen}");
}

public static class L09_Workflows
{
    public static Workflow Construir()
    {
        var normalizar = new Normalizar();
        var clasificar = new Clasificar();
        var urgente = new Atender("urgente", "Guardia (responde en 15 min)");
        var normal = new Atender("normal", "Cola normal (responde en 24 h)");

        return new WorkflowBuilder(normalizar)                       // el ejecutor de inicio
            .AddEdge(normalizar, clasificar)                          // arista directa
            .AddEdge<Ticket>(clasificar, urgente, t => t!.Urgente)    // aristas condicionales: el switch del grafo
            .AddEdge<Ticket>(clasificar, normal, t => !t!.Urgente)
            .WithOutputFrom(urgente, normal)
            .Build();
    }

    public static async Task EjecutarAsync(CancellationToken ct)
    {
        Consola.Leccion(9, "Workflows", "Ejecutores conectados por aristas en un grafo. Determinista, observable y con estado: el camino lo decides tú, no el modelo.");
        foreach (var mensaje in new[] { "  No puedo pagar, la tarjeta da error  ", "¿Cuándo llega mi envío?" })
        {
            Consola.Paso($"Entrada: «{mensaje.Trim()}»");
            // Construir() en cada corrida: un workflow con instancias de ejecutores propias no se reutiliza entre corridas.
            await using Run run = await InProcessExecution.RunAsync(Construir(), mensaje, cancellationToken: ct);
            foreach (WorkflowEvent e in run.OutgoingEvents)
            {
                switch (e)
                {
                    case ExecutorCompletedEvent paso: Consola.Info($"{paso.ExecutorId,-11} → {paso.Data}"); break;
                    case WorkflowOutputEvent salida: Consola.Ok($"salida: {salida.As<string>()}"); break;
                    // Un ejecutor que lanza NO tumba la llamada: queda como evento. Si no lo miras, falla en silencio.
                    case ExecutorFailedEvent falla: Consola.Mal($"{falla.ExecutorId} falló: {falla.Data}"); break;
                    case WorkflowErrorEvent error: Consola.Mal($"el workflow falló: {error.Data}"); break;
                }
            }
        }

        Consola.Recuerda(
            "Mira ExecutorFailedEvent y WorkflowErrorEvent: un ejecutor que lanza no propaga la excepción, la convierte en evento.",
            "Agente cuando el camino es abierto (una conversación); workflow cuando se puede dibujar (un proceso).",
            "Aristas: directas, condicionales, switch (AddSwitch), abanico (AddFanOutEdge) y convergencia (AddFanInBarrierEdge).",
            "Un ejecutor puede ser un agente: AIAgent se convierte en ExecutorBinding. Así se mezclan reglas y modelos (lección 10).",
            "Con un CheckpointManager el workflow se pausa y se reanuda: procesos largos y aprobaciones humanas.");
    }
}
