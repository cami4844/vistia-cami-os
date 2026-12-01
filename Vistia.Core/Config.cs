using System.Text.Json;
using System.Text.Json.Serialization;

namespace Vistia.Core;

/// <summary>Configuración local; «auto» sigue el tema del sistema cuando puede detectarlo.</summary>
public sealed class Config
{
    public string tema { get; set; } = "auto";
    public bool autoinicio { get; set; } = true;
    public bool pausado { get; set; } = false;
    public bool autogiro { get; set; } = true;

    [JsonIgnore]
    public string TemaEfectivo => ResolverTema(tema);

    private static string Carpeta
    {
        get
        {
            string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Vistia");
            Directory.CreateDirectory(p);
            return p;
        }
    }

    private static string Ruta => Path.Combine(Carpeta, "config.json");

    public static Config Cargar()
    {
        try
        {
            if (File.Exists(Ruta))
            {
                var config = JsonSerializer.Deserialize<Config>(File.ReadAllText(Ruta)) ?? new Config();
                if (config.tema is not ("auto" or "claro" or "oscuro")) config.tema = "auto";
                return config;
            }
        }
        catch { }
        return new Config();
    }

    public void Guardar()
    {
        try
        {
            string temporal = Ruta + ".tmp";
            File.WriteAllText(temporal, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporal, Ruta, true);
        }
        catch { }
    }

    public void AlternarTema()
    {
        tema = tema switch
        {
            "auto" => TemaEfectivo == "oscuro" ? "claro" : "oscuro",
            "claro" => "oscuro",
            _ => "auto"
        };
        Guardar();
    }

    public static string ResolverTema(string preferencia)
    {
        if (preferencia is "claro" or "oscuro") return preferencia;
        try
        {
            string forzado = Environment.GetEnvironmentVariable("VISTIA_TEMA") ?? "";
            if (forzado.Equals("oscuro", StringComparison.OrdinalIgnoreCase)) return "oscuro";
            if (forzado.Equals("claro", StringComparison.OrdinalIgnoreCase)) return "claro";
            if (OperatingSystem.IsWindows())
            {
                object? valor = Microsoft.Win32.Registry.GetValue(
                    @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    "AppsUseLightTheme", 1);
                if (valor is int claro) return claro == 0 ? "oscuro" : "claro";
            }
            string gtk = Environment.GetEnvironmentVariable("GTK_THEME") ?? "";
            if (gtk.Contains("dark", StringComparison.OrdinalIgnoreCase)) return "oscuro";
        }
        catch { }
        return "claro";
    }
}
