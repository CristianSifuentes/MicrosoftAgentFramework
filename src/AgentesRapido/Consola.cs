namespace AgentesRapido;

/// <summary>La única voz de la consola: así cada lección se lee igual.</summary>
public static class Consola
{
    private static readonly Lock Candado = new(); // el streaming y los middleware escriben desde varios lugares

    public static void Leccion(int n, string titulo, string idea)
    {
        lock (Candado)
        {
            Console.WriteLine();
            Console.WriteLine($"══ {n}. {titulo} ".PadRight(90, '═'));
            Console.WriteLine($"  Idea: {idea}");
        }
    }

    public static void Paso(string texto) => Escribir($"\n▸ {texto}");
    public static void Info(string texto) => Escribir($"   {texto}");
    public static void Ok(string texto) => Escribir($"   ✓ {texto}");
    public static void Mal(string texto) => Escribir($"   ✗ {texto}");
    public static void Nota(string texto) => Escribir($"   · {texto}");

    public static void Recuerda(params string[] ideas)
    {
        Escribir("\n  Recuerda:");
        foreach (var idea in ideas) Escribir($"   - {idea}");
    }

    private static void Escribir(string texto)
    {
        lock (Candado) Console.WriteLine(texto);
    }
}
