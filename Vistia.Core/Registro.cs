using System;
using System.IO;

namespace Vistia.Core;

/// <summary>Registro local compartido; nunca incluye contenido de los archivos previsualizados.</summary>
public static class Registro
{
    private static readonly object Candado = new();

    public static string CarpetaDatos => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vistia");

    public static string RutaRegistro => Path.Combine(CarpetaDatos, "registro.log");

    public static void Escribir(string linea)
    {
        try
        {
            Directory.CreateDirectory(CarpetaDatos);
            lock (Candado)
            {
                File.AppendAllText(RutaRegistro,
                    DateTime.Now.ToString("HH:mm:ss.fff") + "  " + linea + Environment.NewLine);
            }
        }
        catch { }
    }
}
