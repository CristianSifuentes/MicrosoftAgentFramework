// L12 · latencia: lo que la persona espera, y cómo bajarlo.
using System.Diagnostics;
using AgentesRapido.Simulados;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace AgentesRapido.Lecciones;

public static class L12_Latencia
{
    private static ModeloSimulado Lento(string nombre, string texto) => new(nombre, _ => texto) { Latencia = TimeSpan.FromMilliseconds(300), PorPalabra = TimeSpan.Zero };

    public static async Task EjecutarAsync(CancellationToken ct)
    {
        Consola.Leccion(12, "Latencia", "Cada llamada al modelo cuesta cientos de milisegundos. Menos llamadas, en paralelo, cacheadas y con historias cortas.");
        var reloj = new Stopwatch();

        Consola.Paso("1 · Lo independiente, en paralelo");
        var traductor = Lento("traductor", "Translated.").AsAIAgent(name: "Traductor", instructions: "Traduce.");
        var resumidor = Lento("resumidor", "Resumen.").AsAIAgent(name: "Resumidor", instructions: "Resume.");
        reloj.Restart();
        await traductor.RunAsync("texto", cancellationToken: ct);
        await resumidor.RunAsync("texto", cancellationToken: ct);
        Consola.Mal($"uno después del otro: {reloj.ElapsedMilliseconds} ms");
        reloj.Restart();
        await Task.WhenAll(traductor.RunAsync("texto", cancellationToken: ct), resumidor.RunAsync("texto", cancellationToken: ct));
        Consola.Ok($"a la vez (Task.WhenAll o BuildConcurrent): {reloj.ElapsedMilliseconds} ms");

        Consola.Paso("2 · La misma pregunta, cacheada en el IChatClient de abajo");
        var cache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        var faq = new ChatClientBuilder(Lento("faq", "Abrimos de lunes a sábado, de 10 a 19 h.")).UseDistributedCache(cache).Build()
            .AsAIAgent(name: "Faq", instructions: "Responde preguntas frecuentes.");
        foreach (var vez in new[] { "primera", "segunda" })
        {
            reloj.Restart();
            await faq.RunAsync("¿Qué horario tienen?", cancellationToken: ct);
            Consola.Info($"{vez} vez: {reloj.ElapsedMilliseconds,4} ms");
        }
        Consola.Nota("Sirve para preguntas sin sesión (FAQ, clasificación). Con historia, cada turno es distinto y la caché no acierta.");

        Consola.Paso("3 · Una historia acotada: un IChatReducer en el proveedor de historia");
        var modelo = new ModeloSimulado();
        var acotado = modelo.AsAIAgent(new ChatClientAgentOptions
        {
            Name = "Acotado",
            ChatOptions = new ChatOptions { Instructions = "Soporte." },
#pragma warning disable MEAI001 // MessageCountingChatReducer es experimental en Microsoft.Extensions.AI
            ChatHistoryProvider = new InMemoryChatHistoryProvider(new InMemoryChatHistoryProviderOptions { ChatReducer = new MessageCountingChatReducer(4) }),
#pragma warning restore MEAI001
        });
        var sesion = await acotado.CreateSessionAsync(ct);
        for (var i = 1; i <= 6; i++) await acotado.RunAsync($"pregunta {i}", sesion, cancellationToken: ct);
        Consola.Ok($"Después de 6 turnos, el modelo recibió {modelo.UltimaHistoria.Count} mensajes, no 11: menos tokens que leer.");

        Consola.Paso("4 · Lo que no necesita un modelo, sin modelo");
        reloj.Restart();
        await using (var run = await Microsoft.Agents.AI.Workflows.InProcessExecution.RunAsync(L09_Workflows.Construir(), "no puedo pagar", cancellationToken: ct)) { }
        Consola.Ok($"Clasificar con reglas (lección 9): {reloj.ElapsedMilliseconds} ms, contra cientos con un modelo.");

        Consola.Recuerda(
            "Streaming (lección 2) no acorta el total, pero adelanta el primer token: es la latencia que se percibe.",
            "Modelo chico para tareas chicas (clasificar, extraer); el grande solo donde hace falta razonar.",
            "Mide con OpenTelemetry (UseOpenTelemetry en el agente y en el IChatClient): cada corrida, herramienta y llamada con su duración.");
    }
}
