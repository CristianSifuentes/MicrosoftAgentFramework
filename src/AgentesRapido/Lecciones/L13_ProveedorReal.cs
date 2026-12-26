// L13 · el mismo agente, con un modelo de verdad.
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace AgentesRapido.Lecciones;

public static class L13_ProveedorReal
{
    public static async Task EjecutarAsync(CancellationToken ct)
    {
        Consola.Leccion(13, "Un proveedor real", "Cambiar de modelo es cambiar el IChatClient. Las lecciones 1 a 12 no se tocan.");
        Consola.Info("OpenAI:        new OpenAI.Chat.ChatClient(\"gpt-4o-mini\", clave).AsIChatClient().AsAIAgent(...)");
        Consola.Info("Azure OpenAI:  new AzureOpenAIClient(endpoint, new DefaultAzureCredential()).GetChatClient(despliegue).AsIChatClient().AsAIAgent(...)");
        Consola.Info("Ollama, Foundry, otros: cualquier IChatClient.");

        var clave = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        if (string.IsNullOrWhiteSpace(clave))
        {
            Consola.Nota("Sin OPENAI_API_KEY no se llama a nadie. Con ella: export OPENAI_API_KEY=… && dotnet run --project src/AgentesRapido -- 13");
            return;
        }

        Consola.Paso("Con OPENAI_API_KEY: una pregunta de verdad");
        AIAgent agente = new OpenAI.Chat.ChatClient("gpt-4o-mini", clave).AsIChatClient()
            .AsAIAgent(instructions: "Eres el soporte de una galería de arte. Responde en una línea.", name: "Soporte");
        await foreach (var u in agente.RunStreamingAsync("¿Qué diferencia hay entre una lámina y un original?", cancellationToken: ct))
            Console.Write(u.Text);
        Console.WriteLine();

        Consola.Recuerda(
            "La clave va en variables de entorno o en un almacén de secretos, nunca en el código.",
            "En Azure, DefaultAzureCredential: sin claves en la configuración.");
    }
}
