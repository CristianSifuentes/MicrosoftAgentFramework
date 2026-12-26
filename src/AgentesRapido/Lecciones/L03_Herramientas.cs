// L03 · herramientas: métodos de C# que el modelo decide llamar.
using System.ComponentModel;
using AgentesRapido.Simulados;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace AgentesRapido.Lecciones;

public static class L03_Herramientas
{
    // [Description] NO es decorativo: con él se arma el esquema que recibe el modelo. De su calidad depende que la use bien.
    [Description("Devuelve el precio en USD y la disponibilidad de una obra del catálogo.")]
    public static string PrecioObra([Description("El número de la obra, por ejemplo 1006")] int obraId)
        => obraId switch
        {
            1006 => "Acuarela Puerto de Valparaíso: $389.99, 1 disponible",
            1007 => "Óleo Atardecer en los Andes: $1,250.00, vendida",
            _ => $"No existe la obra {obraId}",
        };

    public static async Task EjecutarAsync(CancellationToken ct)
    {
        Consola.Leccion(3, "Herramientas", "AIFunctionFactory convierte un método en una herramienta; el agente la llama cuando el modelo la pide y le devuelve el resultado.");
        var modelo = new ModeloSimulado();
        var agente = modelo.AsAIAgent(
            instructions: "Usa la herramienta de precios antes de dar un precio.",
            name: "Ventas",
            tools: [AIFunctionFactory.Create(PrecioObra, "precio_obra")]);

        Consola.Paso("El esquema que ve el modelo");
        var herramienta = AIFunctionFactory.Create(PrecioObra, "precio_obra");
        Consola.Info($"{herramienta.Name}: {herramienta.Description}");
        Consola.Info(herramienta.JsonSchema.ToString().Replace("\n", " ").Replace("  ", ""));

        Consola.Paso("Una pregunta que necesita la herramienta");
        var r = await agente.RunAsync("¿Cuál es el precio de la obra 1006?", cancellationToken: ct);
        foreach (var m in r.Messages)
            foreach (var c in m.Contents)
                Consola.Info(c switch
                {
                    FunctionCallContent llamada => $"{m.Role,-9} pide   {llamada.Name}({string.Join(", ", llamada.Arguments!.Select(a => $"{a.Key}: {a.Value}"))})",
                    FunctionResultContent resultado => $"{m.Role,-9} recibe {resultado.Result}",
                    TextContent t => $"{m.Role,-9} dice   {t.Text}",
                    _ => $"{m.Role,-9} {c.GetType().Name}",
                });
        Consola.Ok($"El agente hizo el ida y vuelta solo: {modelo.Llamadas} llamadas al modelo para una pregunta.");

        Consola.Paso("Una pregunta que no la necesita");
        Consola.Info((await agente.RunAsync("Hola, ¿abren el domingo?", cancellationToken: ct)).Text);

        Consola.Recuerda(
            "El modelo decide CUÁNDO y CON QUÉ argumentos; tu código decide QUÉ hace la herramienta. Valida los argumentos como cualquier entrada.",
            "ChatClientAgent ya trae la invocación de funciones (FunctionInvokingChatClient de M.E.AI): no hay bucle que escribir.",
            "Las herramientas también se pueden pasar en cada corrida (ChatClientAgentRunOptions) en vez de al crear el agente.");
    }
}
