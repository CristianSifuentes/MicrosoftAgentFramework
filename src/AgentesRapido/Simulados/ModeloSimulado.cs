// Simulados/ModeloSimulado.cs · un "modelo" determinista y sin red, para aprender Agent Framework sin pagar un token.
using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Extensions.AI;

namespace AgentesRapido.Simulados;

/// <summary>Lo que el modelo recibe en una llamada: la historia y las opciones (instrucciones, herramientas, formato).</summary>
public sealed record Turno(IReadOnlyList<ChatMessage> Historia, ChatOptions? Opciones)
{
    public string Ultimo => Historia.LastOrDefault(m => m.Role == ChatRole.User)?.Text ?? "";
    public string? Instrucciones => Opciones?.Instructions ?? Historia.FirstOrDefault(m => m.Role == ChatRole.System)?.Text;
    public bool PideJson => Opciones?.ResponseFormat is ChatResponseFormatJson;
}

/// <summary>
/// Implementa IChatClient como lo haría el adaptador de OpenAI o de Azure: el agente no nota la diferencia. Reglas:
///   - Si la última entrada es el resultado de una herramienta, responde con ese resultado.
///   - Si le ofrecen herramientas y una palabra del nombre de la herramienta aparece en la pregunta, PIDE llamarla
///     (los argumentos salen de la pregunta: el primer número para un entero, la pregunta entera para un texto).
///   - Si no, responde <paramref name="responder"/> (si se dio) o un eco que cuenta lo que recibió: así se ve qué
///     recuerda el agente, porque el modelo solo sabe lo que viene en la llamada.
///   - Latencia: espera <see cref="Latencia"/> antes del primer token y <see cref="PorPalabra"/> entre palabras.
/// </summary>
public sealed class ModeloSimulado(string nombre = "simulado", Func<Turno, string>? responder = null) : IChatClient
{
    private int _llamadas;

    public TimeSpan Latencia { get; init; } = TimeSpan.FromMilliseconds(5);
    public TimeSpan PorPalabra { get; init; } = TimeSpan.FromMilliseconds(10);

    /// <summary>Cuántas veces se llamó de verdad al "modelo".</summary>
    public int Llamadas => Volatile.Read(ref _llamadas);

    /// <summary>La última historia que recibió: para ver (y probar) qué le mandó el agente.</summary>
    public IReadOnlyList<ChatMessage> UltimaHistoria { get; private set; } = [];

    /// <summary>Las últimas instrucciones que recibió (las del agente más las de los proveedores de contexto).</summary>
    public string? UltimasInstrucciones { get; private set; }

    public async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latencia, cancellationToken);
        var turno = Registrar(messages, options);
        var mensaje = Responder(turno);
        var finish = mensaje.Contents.OfType<FunctionCallContent>().Any() ? ChatFinishReason.ToolCalls : ChatFinishReason.Stop;
        var entrada = turno.Historia.Sum(m => Palabras(m.Text));
        return new ChatResponse(mensaje)
        {
            ModelId = nombre, FinishReason = finish,
            Usage = new UsageDetails { InputTokenCount = entrada, OutputTokenCount = Palabras(mensaje.Text), TotalTokenCount = entrada + Palabras(mensaje.Text) },
        };
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
                                                                                [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await Task.Delay(Latencia, cancellationToken);
        var turno = Registrar(messages, options);
        var mensaje = Responder(turno);
        var id = Guid.NewGuid().ToString("N");
        foreach (var llamada in mensaje.Contents.OfType<FunctionCallContent>())
            yield return new ChatResponseUpdate(ChatRole.Assistant, [llamada]) { MessageId = id, ModelId = nombre };

        var palabras = mensaje.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < palabras.Length; i++)
        {
            if (i > 0) await Task.Delay(PorPalabra, cancellationToken);
            yield return new ChatResponseUpdate(ChatRole.Assistant, (i == 0 ? "" : " ") + palabras[i]) { MessageId = id, ModelId = nombre };
        }
    }

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceKey is not null ? null
        : serviceType == typeof(ChatClientMetadata) ? new ChatClientMetadata("simulado", null, nombre)
        : serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose() { }

    private Turno Registrar(IEnumerable<ChatMessage> messages, ChatOptions? options)
    {
        Interlocked.Increment(ref _llamadas);
        var turno = new Turno(messages.ToList(), options);
        UltimaHistoria = turno.Historia;
        UltimasInstrucciones = turno.Instrucciones;
        return turno;
    }

    private ChatMessage Responder(Turno turno)
    {
        if (turno.Historia.LastOrDefault()?.Role == ChatRole.Tool &&
            turno.Historia[^1].Contents.OfType<FunctionResultContent>().LastOrDefault() is { } resultado)
            return new(ChatRole.Assistant, $"Según la herramienta: {resultado.Result}");

        if (turno.Historia.LastOrDefault()?.Role == ChatRole.User && Herramienta(turno) is { } llamada)
            return new(ChatRole.Assistant, [llamada]);

        if (responder is not null) return new(ChatRole.Assistant, responder(turno));

        var usuarios = turno.Historia.Where(m => m.Role == ChatRole.User).Select(m => $"«{m.Text}»");
        return new(ChatRole.Assistant,
            $"[{nombre}] Veo {turno.Historia.Count} {(turno.Historia.Count == 1 ? "mensaje" : "mensajes")}; me preguntaron {string.Join(", ", usuarios)}.");
    }

    private static FunctionCallContent? Herramienta(Turno turno)
    {
        var pregunta = Normalizar(turno.Ultimo);
        // La herramienta cuyo nombre comparte MÁS palabras con la pregunta (en empate, la primera que se ofreció).
        var f = (turno.Opciones?.Tools?.OfType<AIFunctionDeclaration>() ?? [])
            .Select(h => (Herramienta: h, Coincidencias: h.Name.Split('_').Count(p => p.Length >= 4 && pregunta.Contains(Normalizar(p)))))
            .Where(x => x.Coincidencias > 0)
            .OrderByDescending(x => x.Coincidencias)
            .Select(x => x.Herramienta)
            .FirstOrDefault();
        if (f is not null)
        {
            var argumentos = new Dictionary<string, object?>();
            if (f.JsonSchema.TryGetProperty("properties", out var propiedades))
                foreach (var p in propiedades.EnumerateObject())
                    argumentos[p.Name] = p.Value.TryGetProperty("type", out var tipo) && tipo.GetString() == "integer" ? Numero(turno.Ultimo) : turno.Ultimo;
            return new FunctionCallContent($"llamada-{Guid.NewGuid():N}"[..14], f.Name, argumentos);
        }
        return null;
    }

    private static string Normalizar(string s) => new string(s.ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD)
        .Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray());

    private static int? Numero(string texto) => texto.Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Select(p => int.TryParse(p.Trim('#', '?', '¿', '.', ','), out var n) ? n : (int?)null).FirstOrDefault(n => n is not null);

    private static int Palabras(string? texto) => string.IsNullOrWhiteSpace(texto) ? 0 : texto.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;

    /// <summary>Un JSON de ejemplo, para que la lección de salida estructurada se lea igual que con un modelo real.</summary>
    public static string Json(object valor) => JsonSerializer.Serialize(valor, JsonSerializerOptions.Web);
}
