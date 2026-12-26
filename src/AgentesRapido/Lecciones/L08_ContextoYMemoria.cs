// L08 · proveedores de contexto: memoria que se inyecta antes de cada corrida y se aprende después.
using System.Text.RegularExpressions;
using AgentesRapido.Simulados;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace AgentesRapido.Lecciones;

/// <summary>
/// Antes de cada corrida (ProvideAIContextAsync) agrega instrucciones con lo que sabe del cliente; después de cada corrida
/// (StoreAIContextAsync) aprende de lo que el cliente dijo. Lo aprendido vive en el StateBag de la SESIÓN: se serializa con
/// ella (lección 5) y no se mezcla entre clientes. Así funcionan también los proveedores de memoria externos (mem0, RAG).
/// </summary>
public sealed partial class MemoriaDelCliente : AIContextProvider
{
    private const string Clave = "cliente.nombre";

    [GeneratedRegex(@"me llamo (\p{L}+)", RegexOptions.IgnoreCase)]
    private static partial Regex MeLlamo();

    protected override ValueTask<AIContext> ProvideAIContextAsync(InvokingContext context, CancellationToken cancellationToken = default)
        => ValueTask.FromResult(context.Session is { } s && s.StateBag.TryGetValue<string>(Clave, out var nombre) && nombre is not null
            ? new AIContext { Instructions = $"El cliente se llama {nombre}. Salúdalo por su nombre." }
            : new AIContext());

    protected override ValueTask StoreAIContextAsync(InvokedContext context, CancellationToken cancellationToken = default)
    {
        foreach (var m in context.RequestMessages)
            if (MeLlamo().Match(m.Text) is { Success: true } encontrado)
                context.Session?.StateBag.SetValue(Clave, encontrado.Groups[1].Value);
        return ValueTask.CompletedTask;
    }
}

public static class L08_ContextoYMemoria
{
    public static async Task EjecutarAsync(CancellationToken ct)
    {
        Consola.Leccion(8, "Contexto y memoria", "Un AIContextProvider agrega instrucciones, mensajes o herramientas antes de cada corrida, y aprende después.");
        var modelo = new ModeloSimulado(responder: t => t.Instrucciones?.Contains("se llama") == true
            ? $"¡Hola, {Regex.Match(t.Instrucciones, @"se llama (\p{L}+)").Groups[1].Value}! ¿En qué te ayudo?"
            : "¡Hola! ¿En qué te ayudo?");
        var agente = modelo.AsAIAgent(new ChatClientAgentOptions
        {
            Name = "Soporte",
            ChatOptions = new ChatOptions { Instructions = "Soporte de la galería." },
            AIContextProviders = [new MemoriaDelCliente()],
        });

        Consola.Paso("Primera conversación: el cliente se presenta");
        var sesion = await agente.CreateSessionAsync(ct);
        Consola.Info((await agente.RunAsync("Hola, me llamo Agustina", sesion, cancellationToken: ct)).Text);
        Consola.Info((await agente.RunAsync("Hola otra vez", sesion, cancellationToken: ct)).Text);
        Consola.Ok($"Instrucciones que recibió el modelo: «{modelo.UltimasInstrucciones?.ReplaceLineEndings(" / ")}»");

        Consola.Paso("La memoria viaja con la sesión serializada");
        var json = await agente.SerializeSessionAsync(sesion, cancellationToken: ct);
        var revivida = await agente.DeserializeSessionAsync(json, cancellationToken: ct);
        Consola.Info((await agente.RunAsync("Hola", revivida, cancellationToken: ct)).Text);

        Consola.Paso("Otra sesión no sabe nada de Agustina");
        Consola.Info((await agente.RunAsync("Hola", await agente.CreateSessionAsync(ct), cancellationToken: ct)).Text);

        Consola.Recuerda(
            "Historia (ChatHistoryProvider) = lo que se dijo. Contexto (AIContextProvider) = lo que el agente debe saber ahora.",
            "RAG es un proveedor de contexto: busca en un vector store con la pregunta y agrega los trozos como mensajes.",
            "Guarda lo aprendido en session.StateBag: se serializa con la sesión y queda aislado por conversación.");
    }
}
