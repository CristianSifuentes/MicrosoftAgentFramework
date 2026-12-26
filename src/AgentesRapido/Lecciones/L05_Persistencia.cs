// L05 · guardar una sesión y retomarla después, aunque el servidor se reinicie.
using System.Collections.Concurrent;
using System.Text.Json;
using AgentesRapido.Simulados;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;  // AsAIAgent extiende IChatClient

namespace AgentesRapido.Lecciones;

/// <summary>El almacén más chico posible. En producción: Redis, SQL Server o Cosmos DB; la forma no cambia.</summary>
public sealed class AlmacenDeSesiones
{
    private readonly ConcurrentDictionary<string, string> _sesiones = new();
    public void Guardar(string id, JsonElement sesion) => _sesiones[id] = sesion.GetRawText();
    public JsonElement? Leer(string id) => _sesiones.TryGetValue(id, out var json) ? JsonDocument.Parse(json).RootElement.Clone() : null;
    public int Bytes(string id) => _sesiones.TryGetValue(id, out var json) ? json.Length : 0;
}

public static class L05_Persistencia
{
    public static async Task EjecutarAsync(CancellationToken ct)
    {
        Consola.Leccion(5, "Persistir la sesión", "SerializeSessionAsync → JsonElement → tu almacén; DeserializeSessionAsync la revive, incluso en otro proceso.");
        var almacen = new AlmacenDeSesiones();

        Consola.Paso("Proceso 1: conversar y guardar (el patrón de POST /chat)");
        {
            var agente = new ModeloSimulado().AsAIAgent(instructions: "Soporte de la galería.", name: "Soporte");
            var sesion = await agente.CreateSessionAsync(ct);
            await agente.RunAsync("Mi pedido es el #941", sesion, cancellationToken: ct);
            await agente.RunAsync("Quiero cambiar la dirección de envío", sesion, cancellationToken: ct);
            almacen.Guardar("usr-42", await agente.SerializeSessionAsync(sesion, cancellationToken: ct));
            Consola.Ok($"Guardada «usr-42»: {almacen.Bytes("usr-42")} bytes de JSON");
        }

        Consola.Paso("Proceso 2: otro agente (el servidor se reinició) retoma la conversación");
        {
            var modelo = new ModeloSimulado();
            var agente = modelo.AsAIAgent(instructions: "Soporte de la galería.", name: "Soporte");
            var guardada = almacen.Leer("usr-42");
            AgentSession sesion = guardada is { } json
                ? await agente.DeserializeSessionAsync(json, cancellationToken: ct)
                : await agente.CreateSessionAsync(ct);
            Consola.Info((await agente.RunAsync("¿Ya quedó?", sesion, cancellationToken: ct)).Text);
            Consola.Ok($"El modelo vio {modelo.UltimaHistoria.Count} mensajes: la conversación del proceso 1 más la pregunta nueva.");
            almacen.Guardar("usr-42", await agente.SerializeSessionAsync(sesion, cancellationToken: ct));
        }

        Consola.Recuerda(
            "Cargar o crear → RunAsync → serializar y guardar: en cada petición, en ese orden.",
            "Serializa con el MISMO tipo de agente que va a deserializar: el JSON lleva el estado de sus proveedores (historia, memoria).",
            "El JSON contiene la conversación del usuario: trátalo como dato personal (cifrado, retención, borrado).");
    }
}
