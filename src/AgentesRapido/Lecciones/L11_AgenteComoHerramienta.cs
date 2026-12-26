// L11 · un agente como herramienta de otro: composición sin workflow.
using AgentesRapido.Simulados;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;  // AsAIAgent extiende IChatClient

namespace AgentesRapido.Lecciones;

public static class L11_AgenteComoHerramienta
{
    public static async Task EjecutarAsync(CancellationToken ct)
    {
        Consola.Leccion(11, "Un agente como herramienta", "AsAIFunction() convierte un agente en una herramienta: el orquestador decide cuándo consultar al especialista.");
        var especialista = new ModeloSimulado("envios", _ => "A Chile, 3 a 5 días hábiles; a México, 7 a 10.")
            .AsAIAgent(instructions: "Sabes de tiempos de envío.", name: "envios", description: "Responde preguntas sobre envíos y tiempos de entrega.");
        var orquestador = new ModeloSimulado("orquestador")
            .AsAIAgent(instructions: "Atiende al cliente; consulta a los especialistas.", name: "Recepcion", tools: [especialista.AsAIFunction()]);

        Consola.Paso("La herramienta que ve el orquestador");
        var funcion = especialista.AsAIFunction();
        Consola.Info($"{funcion.Name}: {funcion.Description}");

        Consola.Paso("Una pregunta del tema del especialista");
        Consola.Ok((await orquestador.RunAsync("¿Cuánto tardan los envíos a Chile?", cancellationToken: ct)).Text);

        Consola.Recuerda(
            "Agente como herramienta: el orquestador mantiene la conversación y pide ayuda puntual.",
            "Handoff (lección 10): el especialista se queda con la conversación. Elige según quién debe responder al final.",
            "La descripción del agente es la descripción de la herramienta: escríbela para el modelo que la va a elegir.");
    }
}
