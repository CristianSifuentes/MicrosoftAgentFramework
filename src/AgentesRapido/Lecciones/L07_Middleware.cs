// L07 · middleware de agente: envolver cada corrida y cada llamada a herramienta.
using System.ComponentModel;
using System.Diagnostics;
using AgentesRapido.Simulados;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace AgentesRapido.Lecciones;

public static class L07_Middleware
{
    [Description("Reembolsa un pedido. Mueve dinero.")]
    public static string ReembolsarPedido([Description("El número de pedido")] int pedidoId) => $"Pedido {pedidoId} reembolsado";

    [Description("Consulta el estado de un pedido.")]
    public static string EstadoPedido([Description("El número de pedido")] int pedidoId) => $"Pedido {pedidoId}: en camino";

    public static async Task EjecutarAsync(CancellationToken ct)
    {
        Consola.Leccion(7, "Middleware", "AsBuilder().Use(...) envuelve al agente como ChatClientBuilder envuelve al modelo: registro, tiempos, permisos, en un solo lugar.");
        var basico = new ModeloSimulado().AsAIAgent(
            instructions: "Soporte de pedidos.", name: "Pedidos",
            tools: [AIFunctionFactory.Create(EstadoPedido, "estado_pedido"), AIFunctionFactory.Create(ReembolsarPedido, "reembolsar_pedido")]);

        AIAgent agente = basico.AsBuilder()
            // 1. Middleware de corrida: antes y después de cada RunAsync (y de RunStreamingAsync).
            .Use(async (mensajes, sesion, opciones, siguiente, token) =>
            {
                var reloj = Stopwatch.StartNew();
                Consola.Nota($"[corrida] entra: «{mensajes.Last().Text}»");
                await siguiente(mensajes, sesion, opciones, token);
                Consola.Nota($"[corrida] sale en {reloj.ElapsedMilliseconds} ms");
            })
            // 2. Middleware de funciones: entre el agente y cada herramienta. Puede mirar, cambiar o negar.
            .Use(async (agenteInterno, contexto, siguiente, token) =>
            {
                Consola.Nota($"[función] {contexto.Function.Name}({string.Join(", ", contexto.Arguments.Select(a => $"{a.Key}: {a.Value}"))})");
                if (contexto.Function.Name == "reembolsar_pedido")
                {
                    Consola.Mal("[función] negada: mover dinero necesita a una persona");
                    return "No autorizado: un reembolso lo aprueba una persona del equipo.";
                }
                return await siguiente(contexto, token);
            })
            .Build();

        Consola.Paso("Una herramienta permitida");
        Consola.Ok((await agente.RunAsync("¿Cuál es el estado del pedido 941?", cancellationToken: ct)).Text);

        Consola.Paso("Una herramienta negada por el middleware");
        Consola.Ok((await agente.RunAsync("Quiero reembolsar el pedido 941", cancellationToken: ct)).Text);

        Consola.Recuerda(
            "Middleware de corrida: registro, métricas, límites de frecuencia, filtros de contenido.",
            "Middleware de funciones: auditoría y permisos. Lo que mueve dinero o borra datos pasa por aquí (o por UseToolApproval).",
            "Debajo del agente sigue habiendo un IChatClient: el middleware de M.E.AI (caché, telemetría) se pone ahí.");
    }
}
