# MicrosoftAgentFramework

Microsoft Agent Framework (MAF) 1.29 en .NET 11, para aprenderlo rápido: 13 lecciones de consola que corren **sin clave
de API** contra un modelo simulado, 14 pruebas que comprueban lo que cada lección afirma, y las trampas que aparecieron
al escribirlas. MAF es el sucesor de Semantic Kernel y AutoGen; se construye sobre `Microsoft.Extensions.AI`.

```bash
dotnet run --project src/AgentesRapido -- --todas     # las 13 lecciones
dotnet run --project src/AgentesRapido -- 9           # una sola
dotnet test                                           # 14 pruebas
OPENAI_API_KEY=… dotnet run --project src/AgentesRapido -- 13   # la misma idea con un modelo real
```

Si solo tienes otra versión del runtime: `export DOTNET_ROLL_FORWARD=Major`.

## Lo esencial en un minuto

```csharp
using Microsoft.Agents.AI;          // AIAgent, AgentSession, AIContextProvider, middleware
using Microsoft.Extensions.AI;      // IChatClient, AIFunctionFactory y la extensión AsAIAgent

// 1. Un agente = un IChatClient (OpenAI, Azure, Ollama…) + instrucciones + nombre. Sin estado: singleton.
AIAgent agente = chatClient.AsAIAgent(instructions: "Eres el soporte de la galería.", name: "Soporte",
                                      tools: [AIFunctionFactory.Create(PrecioObra, "precio_obra")]);

// 2. La conversación vive en la sesión, no en el agente.
AgentSession sesion = await agente.CreateSessionAsync();
AgentResponse r = await agente.RunAsync("¿Cuánto cuesta la obra 1006?", sesion);
await foreach (var u in agente.RunStreamingAsync("¿Y el envío?", sesion)) Console.Write(u.Text);

// 3. Guardarla y retomarla (otro proceso, otro día).
JsonElement json = await agente.SerializeSessionAsync(sesion);
AgentSession otra = await agente.DeserializeSessionAsync(json);

// 4. Un objeto en vez de texto.
AgentResponse<Ticket> t = await agente.RunAsync<Ticket>("no puedo pagar");

// 5. Middleware: alrededor de cada corrida y de cada herramienta.
AIAgent conReglas = agente.AsBuilder()
    .Use(async (mensajes, sesion, opciones, siguiente, ct) => { /* antes */ await siguiente(mensajes, sesion, opciones, ct); /* después */ })
    .Use(async (a, contexto, siguiente, ct) => contexto.Function.Name == "reembolsar" ? "No autorizado" : await siguiente(contexto, ct))
    .Build();

// 6. Workflows: pasos explícitos en un grafo.
Workflow wf = new WorkflowBuilder(normalizar).AddEdge(normalizar, clasificar)
    .AddEdge<Ticket>(clasificar, urgente, t => t!.Urgente).AddEdge<Ticket>(clasificar, normal, t => !t!.Urgente)
    .WithOutputFrom(urgente, normal).Build();
await using Run run = await InProcessExecution.RunAsync(wf, "No puedo pagar");

// 7. Varios agentes: AgentWorkflowBuilder.BuildSequential / BuildConcurrent / CreateHandoffBuilderWith / Magentic.
```

Paquetes: `Microsoft.Agents.AI` y `Microsoft.Agents.AI.Workflows` (1.29.0, estables), más el adaptador del proveedor
(`Microsoft.Extensions.AI.OpenAI`, `Azure.AI.OpenAI`, …).

## Las lecciones

| # | Lección | La idea |
|---|---|---|
| 1 | El primer agente | `AsAIAgent` sobre cualquier `IChatClient`. Sin sesión, cada corrida empieza de cero. |
| 2 | Streaming | `RunStreamingAsync`: el total es igual, pero el primer token llega antes. |
| 3 | Herramientas | `[Description]` arma el esquema; el agente hace el ida y vuelta con el modelo solo. |
| 4 | Sesiones | Agente singleton, una sesión por conversación, en paralelo sin mezclarse. |
| 5 | Persistir la sesión | Cargar o crear → correr → serializar y guardar: el patrón de `POST /chat`. |
| 6 | Salida estructurada | `RunAsync<T>` pide JSON con el esquema de `T` y lo deserializa. |
| 7 | Middleware | Registro y tiempos por corrida; permisos por herramienta (un reembolso, negado). |
| 8 | Contexto y memoria | Un `AIContextProvider` aprende el nombre del cliente y lo guarda en la sesión. |
| 9 | Workflows | Ejecutores, aristas condicionales y eventos. Clasificar con reglas, sin modelo. |
| 10 | Varios agentes | Secuencial (redactor → revisor) y concurrente (legal y logística a la vez). |
| 11 | Un agente como herramienta | `AsAIFunction()`: el orquestador consulta al especialista. |
| 12 | Latencia | Paralelo, caché en el `IChatClient`, historia acotada con un `IChatReducer`, reglas en vez de modelo. |
| 13 | Un proveedor real | Cambiar el `IChatClient`; nada más cambia. |

## Agente o workflow

| Si… | Usa |
|---|---|
| Una función lo resuelve | Una función. Sin modelo, sin latencia, sin costo. |
| El camino es abierto (una conversación de soporte) | Un agente con herramientas y sesión. |
| El camino se puede dibujar (clasificar → enrutar → atender) | Un workflow; sus pasos pueden ser funciones o agentes. |
| Varias opiniones independientes | `BuildConcurrent`. |
| Una línea de montaje | `BuildSequential`. |
| Un especialista debe quedarse con la conversación | Handoff. |
| Un especialista responde algo puntual | Agente como herramienta (`AsAIFunction`). |

## Lo que se descubrió al escribir las lecciones

Verificado contra 1.29.0; cada punto tiene una prueba o una lección que lo muestra.

- `AsAIAgent` está en el namespace `Microsoft.Extensions.AI` (extiende `IChatClient`), no en `Microsoft.Agents.AI`.
- Un ejecutor que lanza **no** propaga la excepción: queda como `ExecutorFailedEvent` y `WorkflowErrorEvent`. Si no los miras, el workflow termina sin salida y sin error.
- Un `Executor<TInput>` (sin salida) no declara tipos de salida: `YieldOutputAsync` falla. Usa `Executor<TInput, TOutput>` y `WithOutputFrom`.
- Un `Workflow` construido con instancias de ejecutores no se puede correr dos veces (salvo que implementen `IResettableExecutor`): constrúyelo por corrida o usa fábricas (`BindExecutor`).
- En `BuildSequential`, el segundo agente recibe la respuesta del primero como mensaje **de usuario** con `AuthorName = "Redactor"`.
- En un workflow de agentes, la corrida arranca al enviar `new TurnToken(emitEvents: true)`.
- `SerializeSessionAsync` es asíncrono y devuelve `JsonElement`; la memoria de los `AIContextProvider` (en `session.StateBag`) viaja dentro.
- `MessageCountingChatReducer` es experimental (`MEAI001`).

## De Semantic Kernel y AutoGen a MAF (equivalencias aproximadas)

| Antes | En MAF |
|---|---|
| `ChatCompletionAgent` + `Kernel` (SK) | `ChatClientAgent` sobre un `IChatClient` (`AsAIAgent`) |
| `[KernelFunction]` / plugins (SK) | `AIFunctionFactory.Create` + `[Description]` |
| `ChatHistory` / `AgentThread` | `AgentSession` (+ `ChatHistoryProvider`) |
| Filtros de SK | Middleware del agente (`AsBuilder().Use`) y del `IChatClient` |
| Process Framework (SK) | Workflows (`WorkflowBuilder`, ejecutores, aristas, checkpoints) |
| Group chat y Magentic (AutoGen) | `AgentWorkflowBuilder.CreateGroupChatBuilderWith` / `CreateMagenticBuilderWith` |

## Estructura

```
src/AgentesRapido/Simulados/ModeloSimulado.cs   Un IChatClient determinista: herramientas, JSON, streaming y latencia
src/AgentesRapido/Lecciones/                    L01 … L13, cada una se corre sola
tests/AgentesRapido.Tests/                      14 pruebas: agente, sesión, herramientas, middleware, memoria, workflows
```

Relacionados: [MicrosoftExtensionsAI](https://github.com/CristianSifuentes/MicrosoftExtensionsAI) (la capa de abajo),
[MicrosoftExtensionsVectorData](https://github.com/CristianSifuentes/MicrosoftExtensionsVectorData) (RAG) y
[MicrosoftMLTokenizers](https://github.com/CristianSifuentes/MicrosoftMLTokenizers) (contar y recortar tokens).
