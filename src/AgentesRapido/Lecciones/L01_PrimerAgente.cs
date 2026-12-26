// L01 · el primer agente: un IChatClient, unas instrucciones y un nombre.
using AgentesRapido.Simulados;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace AgentesRapido.Lecciones;

public static class L01_PrimerAgente
{
    public static async Task EjecutarAsync(CancellationToken ct)
    {
        Consola.Leccion(1, "El primer agente", "Un AIAgent = un IChatClient + instrucciones + nombre. Es SIN ESTADO: la conversación vive aparte, en una sesión.");

        Consola.Paso("Crear: cualquier IChatClient (OpenAI, Azure, Ollama… o este simulado) → AsAIAgent");
        IChatClient modelo = new ModeloSimulado();
        AIAgent agente = modelo.AsAIAgent(instructions: "Eres el soporte de una galería de arte. Responde breve.", name: "Soporte");
        Consola.Info($"agente.Name = {agente.Name} · agente.Id = {agente.Id[..8]}… · tipo {agente.GetType().Name}");

        Consola.Paso("Correr: RunAsync(pregunta) → AgentResponse");
        AgentResponse r = await agente.RunAsync("¿Tienen acuarelas originales?", cancellationToken: ct);
        Consola.Ok(r.Text);
        Consola.Info($"Mensajes en la respuesta: {r.Messages.Count} · uso: {r.Usage?.TotalTokenCount} tokens (simulados)");

        Consola.Paso("Sin sesión no hay memoria: cada RunAsync empieza de cero");
        var segunda = await agente.RunAsync("¿Y cuánto cuestan?", cancellationToken: ct);
        Consola.Mal(segunda.Text);
        Consola.Nota("El modelo vio UN mensaje: no sabe de qué «cuánto cuestan» le hablan. La lección 4 lo arregla con AgentSession.");

        Consola.Recuerda(
            "AsAIAgent viene de Microsoft.Agents.AI y extiende IChatClient (Microsoft.Extensions.AI): todo lo que sabes de M.E.AI sigue valiendo.",
            "Un agente sin estado se registra como singleton: atiende muchas conversaciones a la vez.",
            "Regla de oro de la documentación: si puedes escribir una función que resuelva la tarea, escribe la función.");
    }
}
