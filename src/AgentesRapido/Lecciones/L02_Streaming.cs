// L02 · streaming: el primer token importa más que el último.
using System.Diagnostics;
using AgentesRapido.Simulados;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;  // AsAIAgent extiende IChatClient

namespace AgentesRapido.Lecciones;

public static class L02_Streaming
{
    public static async Task EjecutarAsync(CancellationToken ct)
    {
        Consola.Leccion(2, "Streaming", "RunStreamingAsync entrega AgentResponseUpdate a medida que el modelo escribe: la persona ve algo en cuanto existe.");
        var modelo = new ModeloSimulado(responder: _ => "La acuarela del puerto de Valparaíso es original, mide 40 por 30 centímetros y está disponible para envío inmediato.")
        {
            Latencia = TimeSpan.FromMilliseconds(300), PorPalabra = TimeSpan.FromMilliseconds(40),
        };
        var agente = modelo.AsAIAgent(instructions: "Describe las obras.", name: "Catalogo");

        Consola.Paso("RunAsync: nada hasta el final");
        var reloj = Stopwatch.StartNew();
        var completa = await agente.RunAsync("Describe la acuarela", cancellationToken: ct);
        Consola.Info($"{reloj.ElapsedMilliseconds,5} ms hasta ver la primera palabra (y la última): «{completa.Text[..40]}…»");

        Consola.Paso("RunStreamingAsync: palabra por palabra");
        reloj.Restart();
        long? primera = null;
        Console.Write("   ");
        await foreach (AgentResponseUpdate u in agente.RunStreamingAsync("Describe la acuarela", cancellationToken: ct))
        {
            primera ??= reloj.ElapsedMilliseconds;
            Console.Write(u.Text);
        }
        Console.WriteLine();
        Consola.Ok($"primera palabra a los {primera} ms · última a los {reloj.ElapsedMilliseconds} ms");

        Consola.Paso("Juntar las actualizaciones en una respuesta");
        var juntas = await agente.RunStreamingAsync("Describe la acuarela", cancellationToken: ct).ToAgentResponseAsync(ct);
        Consola.Info($"ToAgentResponseAsync → {juntas.Text.Split(' ').Length} palabras, igual que RunAsync: {juntas.Text == completa.Text}");

        Consola.Recuerda(
            "El tiempo total es el mismo; lo que baja es el tiempo hasta el primer token, que es lo que la persona percibe.",
            "En ASP.NET Core: devuelve el IAsyncEnumerable (o Server-Sent Events) y el navegador pinta mientras llega.",
            "ToAgentResponseAsync arma la respuesta completa al final, para guardarla o registrarla.");
    }
}
