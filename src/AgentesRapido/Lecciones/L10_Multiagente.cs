// L10 · orquestación de agentes: en secuencia y en paralelo, con AgentWorkflowBuilder.
using AgentesRapido.Simulados;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;

namespace AgentesRapido.Lecciones;

public static class L10_Multiagente
{
    /// <summary>Corre un workflow de agentes y devuelve la conversación final. TurnToken es la señal de «empiecen».</summary>
    public static async Task<List<ChatMessage>> CorrerAsync(Workflow workflow, string pregunta, Action<string, string>? alHablar, CancellationToken ct)
    {
        await using StreamingRun run = await InProcessExecution.RunStreamingAsync(workflow, new List<ChatMessage> { new(ChatRole.User, pregunta) }, cancellationToken: ct);
        await run.TrySendMessageAsync(new TurnToken(emitEvents: true));
        var textos = new Dictionary<string, string>();
        await foreach (WorkflowEvent e in run.WatchStreamAsync(ct))
        {
            if (e is AgentResponseUpdateEvent u)
                textos[u.ExecutorId] = textos.GetValueOrDefault(u.ExecutorId, "") + u.Update.Text;
            else if (e is ExecutorFailedEvent or WorkflowErrorEvent) // fallar en voz alta: si no, el workflow termina sin salida
                throw new InvalidOperationException($"El workflow falló: {e.Data}");
            else if (e is WorkflowOutputEvent salida)
            {
                foreach (var (quien, texto) in textos) alHablar?.Invoke(quien, texto);
                return salida.As<List<ChatMessage>>()!;
            }
        }
        return [];
    }

    public static async Task EjecutarAsync(CancellationToken ct)
    {
        Consola.Leccion(10, "Varios agentes", "AgentWorkflowBuilder arma los patrones comunes: secuencial, concurrente, handoff, chat grupal y Magentic.");

        AIAgent redactor = new ModeloSimulado("redactor", t => $"Borrador: gracias por escribir; sobre «{t.Ultimo}», tu pedido sale mañana.")
            .AsAIAgent(instructions: "Redacta una respuesta al cliente.", name: "Redactor");
        var modeloRevisor = new ModeloSimulado("revisor", t =>
            $"Revisado: {t.Historia.Last(m => m.Text.StartsWith("Borrador")).Text.Replace("Borrador: ", "")} Quedo atento.");
        AIAgent revisor = modeloRevisor.AsAIAgent(instructions: "Revisa el tono y cierra con amabilidad.", name: "Revisor");

        Consola.Paso("Secuencial: cada agente ve lo que escribió el anterior");
        var conversacion = await CorrerAsync(AgentWorkflowBuilder.BuildSequential([redactor, revisor]), "¿Cuándo sale mi pedido?",
                                             (quien, texto) => Consola.Info($"{quien.Split('_')[0],-9} {texto}"), ct);
        Consola.Ok($"Conversación final: {conversacion.Count} mensajes ({string.Join(" → ", conversacion.Select(m => m.AuthorName ?? m.Role.Value))})");
        Consola.Info($"Lo que recibió el revisor: {string.Join(" → ", modeloRevisor.UltimaHistoria.Select(m => $"{m.Role}{(m.AuthorName is null ? "" : $" ({m.AuthorName})")}"))}");
        Consola.Nota("Para el revisor, lo del redactor llega como un mensaje de USUARIO firmado por «Redactor»: cada agente habla como «assistant» solo de sí mismo.");

        Consola.Paso("Concurrente: los mismos datos, varios especialistas a la vez");
        AIAgent legal = new ModeloSimulado("legal", _ => "Legal: la devolución aplica dentro de 30 días.").AsAIAgent(name: "Legal", instructions: "Revisa lo legal.");
        AIAgent logistica = new ModeloSimulado("logistica", _ => "Logística: el retiro se agenda en 48 h.").AsAIAgent(name: "Logistica", instructions: "Revisa lo logístico.");
        var respuestas = await CorrerAsync(AgentWorkflowBuilder.BuildConcurrent([legal, logistica]), "Quiero devolver una lámina", null, ct);
        foreach (var m in respuestas.Where(m => m.Role == ChatRole.Assistant)) Consola.Info(m.Text);

        Consola.Recuerda(
            "Secuencial: una línea de montaje (redactar → revisar → traducir).",
            "Concurrente: opiniones independientes en paralelo; el agregador junta las respuestas. Baja la latencia total.",
            "Handoff: un agente pasa la conversación a otro (triage → especialista). Magentic: un gerente planifica y delega.");
    }
}
