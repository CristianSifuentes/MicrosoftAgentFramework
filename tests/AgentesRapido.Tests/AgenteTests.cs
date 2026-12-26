// Lo que cada lección afirma, comprobado contra el modelo simulado.
using System.ComponentModel;
using AgentesRapido.Lecciones;
using AgentesRapido.Simulados;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;

namespace AgentesRapido.Tests;

public class AgenteTests
{
    private static (ModeloSimulado Modelo, AIAgent Agente) Armar(Func<Turno, string>? responder = null)
    {
        var modelo = new ModeloSimulado(responder: responder) { PorPalabra = TimeSpan.Zero };
        return (modelo, modelo.AsAIAgent(instructions: "Soporte.", name: "Soporte"));
    }

    [Fact]
    public async Task Sin_sesion_cada_corrida_empieza_de_cero_y_con_sesion_recuerda()
    {
        var (modelo, agente) = Armar();
        await agente.RunAsync("uno");
        await agente.RunAsync("dos");
        Assert.Single(modelo.UltimaHistoria);

        var sesion = await agente.CreateSessionAsync();
        await agente.RunAsync("uno", sesion);
        await agente.RunAsync("dos", sesion);
        Assert.Equal(3, modelo.UltimaHistoria.Count); // pregunta, respuesta, pregunta
    }

    [Fact]
    public async Task Una_sesion_serializada_se_retoma_con_otro_agente()
    {
        var (_, primero) = Armar();
        var sesion = await primero.CreateSessionAsync();
        await primero.RunAsync("Mi pedido es el #941", sesion);
        var json = await primero.SerializeSessionAsync(sesion);

        var (modelo, segundo) = Armar();
        await segundo.RunAsync("¿Ya quedó?", await segundo.DeserializeSessionAsync(json));

        Assert.Equal(3, modelo.UltimaHistoria.Count);
        Assert.Contains(modelo.UltimaHistoria, m => m.Text.Contains("#941"));
    }

    [Fact]
    public async Task El_agente_llama_la_herramienta_y_le_devuelve_el_resultado_al_modelo()
    {
        var modelo = new ModeloSimulado();
        var agente = modelo.AsAIAgent(name: "Ventas", instructions: "Precios.", tools: [AIFunctionFactory.Create(L03_Herramientas.PrecioObra, "precio_obra")]);

        var r = await agente.RunAsync("¿Cuál es el precio de la obra 1006?");

        Assert.Equal(2, modelo.Llamadas);
        Assert.Contains("$389.99", r.Text);
        Assert.Contains(r.Messages.SelectMany(m => m.Contents), c => c is FunctionCallContent { Name: "precio_obra" });
    }

    [Fact]
    public async Task El_middleware_de_funciones_puede_negar_una_herramienta()
    {
        var reembolsos = 0;
        [Description("Reembolsa un pedido.")]
        string Reembolsar([Description("El pedido")] int pedidoId) { reembolsos++; return "ok"; }

        var agente = new ModeloSimulado().AsAIAgent(name: "Pedidos", instructions: "Pedidos.", tools: [AIFunctionFactory.Create(Reembolsar, "reembolsar_pedido")])
            .AsBuilder()
            .Use(async (_, contexto, siguiente, token) => contexto.Function.Name == "reembolsar_pedido" ? "No autorizado" : await siguiente(contexto, token))
            .Build();

        var r = await agente.RunAsync("Quiero reembolsar el pedido 941");

        Assert.Equal(0, reembolsos);
        Assert.Contains("No autorizado", r.Text);
    }

    [Fact]
    public async Task El_proveedor_de_contexto_recuerda_y_la_memoria_viaja_con_la_sesion()
    {
        var modelo = new ModeloSimulado();
        var agente = modelo.AsAIAgent(new ChatClientAgentOptions
        {
            Name = "Soporte", ChatOptions = new ChatOptions { Instructions = "Soporte." }, AIContextProviders = [new MemoriaDelCliente()],
        });
        var sesion = await agente.CreateSessionAsync();
        await agente.RunAsync("Hola, me llamo Agustina", sesion);

        await agente.RunAsync("Hola", await agente.DeserializeSessionAsync(await agente.SerializeSessionAsync(sesion)));
        Assert.Contains("se llama Agustina", modelo.UltimasInstrucciones);

        await agente.RunAsync("Hola", await agente.CreateSessionAsync());
        Assert.DoesNotContain("Agustina", modelo.UltimasInstrucciones);
    }

    [Fact]
    public async Task RunAsync_de_T_devuelve_el_objeto()
    {
        var (_, agente) = Armar(t => t.PideJson ? ModeloSimulado.Json(new Ticket("pagos", true, "falla el cobro")) : "texto");
        var r = await agente.RunAsync<Ticket>("no puedo pagar");
        Assert.Equal(new Ticket("pagos", true, "falla el cobro"), r.Result);
    }

    [Fact]
    public async Task Con_un_reductor_la_historia_que_ve_el_modelo_queda_acotada()
    {
        var modelo = new ModeloSimulado { PorPalabra = TimeSpan.Zero };
#pragma warning disable MEAI001
        var agente = modelo.AsAIAgent(new ChatClientAgentOptions
        {
            Name = "Acotado",
            ChatHistoryProvider = new InMemoryChatHistoryProvider(new InMemoryChatHistoryProviderOptions { ChatReducer = new MessageCountingChatReducer(4) }),
        });
#pragma warning restore MEAI001
        var sesion = await agente.CreateSessionAsync();
        for (var i = 0; i < 6; i++) await agente.RunAsync($"pregunta {i}", sesion);

        Assert.True(modelo.UltimaHistoria.Count <= 5, $"vio {modelo.UltimaHistoria.Count}");
    }

    [Fact]
    public async Task Un_agente_como_herramienta_responde_por_el_orquestador()
    {
        var especialista = new ModeloSimulado("envios", _ => "3 a 5 días").AsAIAgent(name: "envios", instructions: "Envíos.", description: "Tiempos de envío.");
        var orquestador = new ModeloSimulado().AsAIAgent(name: "Recepcion", instructions: "Atiende.", tools: [especialista.AsAIFunction()]);

        Assert.Contains("3 a 5 días", (await orquestador.RunAsync("¿Cuánto tardan los envíos?")).Text);
    }

    [Fact]
    public async Task El_modelo_simulado_elige_la_herramienta_que_mas_coincide()
    {
        var modelo = new ModeloSimulado();
        var agente = modelo.AsAIAgent(name: "Pedidos", instructions: "Pedidos.", tools:
        [
            AIFunctionFactory.Create(L07_Middleware.EstadoPedido, "estado_pedido"),
            AIFunctionFactory.Create(L07_Middleware.ReembolsarPedido, "reembolsar_pedido"),
        ]);
        Assert.Contains("reembolsado", (await agente.RunAsync("Quiero reembolsar el pedido 7")).Text);
    }
}

public class WorkflowTests
{
    private static async Task<List<WorkflowEvent>> Correr(Workflow workflow, string entrada)
    {
        await using var run = await InProcessExecution.RunAsync(workflow, entrada);
        return [.. run.OutgoingEvents];
    }

    [Theory]
    [InlineData("No puedo pagar con la tarjeta", "Guardia")]
    [InlineData("¿Cuándo llega mi envío?", "Cola normal")]
    public async Task El_workflow_enruta_por_la_arista_condicional(string entrada, string cola)
    {
        var eventos = await Correr(L09_Workflows.Construir(), entrada);

        var salida = Assert.Single(eventos.OfType<WorkflowOutputEvent>());
        Assert.StartsWith(cola, salida.As<string>());
        Assert.DoesNotContain(eventos, e => e is ExecutorFailedEvent or WorkflowErrorEvent);
    }

    [Fact] // Por eso la lección arma el workflow en cada corrida
    public async Task Un_workflow_con_ejecutores_compartidos_no_se_reutiliza()
    {
        var workflow = L09_Workflows.Construir();
        await Correr(workflow, "hola");
        await Assert.ThrowsAsync<InvalidOperationException>(() => Correr(workflow, "hola otra vez"));
    }

    [Fact]
    public async Task En_secuencia_el_segundo_agente_recibe_al_primero_como_usuario_con_nombre()
    {
        var segundo = new ModeloSimulado("b", _ => "listo") { PorPalabra = TimeSpan.Zero };
        var a = new ModeloSimulado("a", _ => "borrador") { PorPalabra = TimeSpan.Zero }.AsAIAgent(name: "Redactor", instructions: "Redacta.");
        var b = segundo.AsAIAgent(name: "Revisor", instructions: "Revisa.");

        var final = await L10_Multiagente.CorrerAsync(AgentWorkflowBuilder.BuildSequential([a, b]), "hola", null, CancellationToken.None);

        Assert.Equal(["hola", "borrador", "listo"], final.Select(m => m.Text));
        Assert.Contains(segundo.UltimaHistoria, m => m.Role == ChatRole.User && m.AuthorName == "Redactor" && m.Text == "borrador");
    }

    [Fact]
    public async Task En_paralelo_responden_todos()
    {
        var agentes = new[] { "uno", "dos", "tres" }.Select(n => new ModeloSimulado(n, _ => $"respuesta {n}") { PorPalabra = TimeSpan.Zero }
            .AsAIAgent(name: n, instructions: n)).ToList<AIAgent>();

        var final = await L10_Multiagente.CorrerAsync(AgentWorkflowBuilder.BuildConcurrent(agentes), "pregunta", null, CancellationToken.None);

        Assert.Equal(["respuesta dos", "respuesta tres", "respuesta uno"], final.Where(m => m.Role == ChatRole.Assistant).Select(m => m.Text).Order());
    }
}
