// Program.cs · el índice de lecciones. Cada lección es un archivo en Lecciones/ y se corre sola.
using System.Text;
using AgentesRapido.Lecciones;

Console.OutputEncoding = Encoding.UTF8;

(int Numero, string Nombre, Func<CancellationToken, Task> Ejecutar)[] lecciones =
[
    (1, "El primer agente", L01_PrimerAgente.EjecutarAsync),
    (2, "Streaming", L02_Streaming.EjecutarAsync),
    (3, "Herramientas", L03_Herramientas.EjecutarAsync),
    (4, "Sesiones (multiturno)", L04_Sesiones.EjecutarAsync),
    (5, "Persistir la sesión", L05_Persistencia.EjecutarAsync),
    (6, "Salida estructurada", L06_SalidaEstructurada.EjecutarAsync),
    (7, "Middleware", L07_Middleware.EjecutarAsync),
    (8, "Contexto y memoria", L08_ContextoYMemoria.EjecutarAsync),
    (9, "Workflows", L09_Workflows.EjecutarAsync),
    (10, "Varios agentes", L10_Multiagente.EjecutarAsync),
    (11, "Un agente como herramienta", L11_AgenteComoHerramienta.EjecutarAsync),
    (12, "Latencia", L12_Latencia.EjecutarAsync),
    (13, "Un proveedor real", L13_ProveedorReal.EjecutarAsync),
];

using var cancelar = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancelar.Cancel(); };

if (args is ["--todas"])
{
    foreach (var l in lecciones) await l.Ejecutar(cancelar.Token);
}
else if (args is [var n] && int.TryParse(n, out var numero) && lecciones.FirstOrDefault(l => l.Numero == numero) is { Ejecutar: not null } elegida)
{
    await elegida.Ejecutar(cancelar.Token);
}
else
{
    Console.WriteLine("Microsoft Agent Framework, en 13 lecciones que corren sin clave de API.\n");
    foreach (var l in lecciones) Console.WriteLine($"  dotnet run --project src/AgentesRapido -- {l.Numero,-2}  {l.Nombre}");
    Console.WriteLine("  dotnet run --project src/AgentesRapido -- --todas");
}
