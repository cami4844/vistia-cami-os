namespace Vistia.Linux;

internal static class Argumentos
{
    public static string[] Rutas(string[] args)
    {
        var rutas = new List<string>();
        bool vista = false;
        foreach (string arg in args)
        {
            if (arg == "--preview") { vista = true; continue; }
            if (!vista || arg.StartsWith("--", StringComparison.Ordinal)) continue;
            try
            {
                string ruta = Path.GetFullPath(arg);
                if (File.Exists(ruta) || Directory.Exists(ruta)) rutas.Add(ruta);
            }
            catch { }
        }
        return rutas.Distinct(StringComparer.Ordinal).ToArray();
    }
}
