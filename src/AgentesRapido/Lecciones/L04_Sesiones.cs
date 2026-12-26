// L04 · sesiones: el estado de la conversación vive en AgentSession, no en el agente.
using AgentesRapido.Simulados;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;  // AsAIAgent extiende IChatClient

namespace AgentesRapido.Lecciones;

public static class L04_Sesiones
{
    public static async Task EjecutarAsync(CancellationToken ct)
    {
        Consola.Leccion(4, "Sesiones (multiturno)", "CreateSessionAsync crea la conversación; pasarla en cada RunAsync hace que el agente vea la historia.");
        var modelo = new ModeloSimulado();
        var agente = modelo.AsAIAgent(instructions: "Soporte de la galería.", name: "Soporte");

        Consola.Paso("Una sesión, tres turnos");
        AgentSession sesion = await agente.CreateSessionAsync(ct);
        foreach (var pregunta in new[] { "Busco una acuarela de Valparaíso", "¿Es original?", "¿Y cuánto cuesta?" })
            Consola.Info((await agente.RunAsync(pregunta, sesion, cancellationToken: ct)).Text);
        Consola.Ok($"En el tercer turno el modelo recibió {modelo.UltimaHistoria.Count} mensajes: las preguntas y las respuestas anteriores.");

        Consola.Paso("Dos sesiones, el mismo agente, en paralelo");
        var ana = await agente.CreateSessionAsync(ct);
        var luis = await agente.CreateSessionAsync(ct);
        await Task.WhenAll(
            agente.RunAsync("Soy Ana, busco un óleo", ana, cancellationToken: ct),
            agente.RunAsync("Soy Luis, busco una lámina", luis, cancellationToken: ct));
        Consola.Info((await agente.RunAsync("¿Qué busco?", ana, cancellationToken: ct)).Text);
        Consola.Info((await agente.RunAsync("¿Qué busco?", luis, cancellationToken: ct)).Text);
        Consola.Ok("Cada sesión ve solo lo suyo: el agente no guarda nada entre ellas.");

        Consola.Paso("¿Dónde está la historia?");
        var historial = ((ChatClientAgent)agente).ChatHistoryProvider;
        Consola.Info($"ChatHistoryProvider = {historial?.GetType().Name ?? "(el del servicio)"}");
        if (historial is InMemoryChatHistoryProvider memoria)
            Consola.Info($"Mensajes guardados en la sesión de Ana: {memoria.GetMessages(ana).Count}");

        Consola.Recuerda(
            "Agente singleton + una sesión por conversación: es el patrón del chatbot de soporte.",
            "Por defecto la historia vive en la sesión, en memoria (InMemoryChatHistoryProvider). Si el servicio guarda la conversación (Responses API, Foundry), la sesión guarda solo su id.",
            "Una historia que crece sin fin cuesta tokens y latencia: InMemoryChatHistoryProvider acepta un IChatReducer para resumirla o recortarla.");
    }
}
