using Avalonia;

namespace Vistia.Linux;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        string[] rutas = Argumentos.Rutas(args);
        if (CanalInstanciaLinux.IntentarEntregar(rutas)) return;
        CanalInstanciaLinux.Iniciar();
        App.RutasIniciales = rutas;
        try { BuildAvaloniaApp().StartWithClassicDesktopLifetime(args); }
        finally { CanalInstanciaLinux.Detener(); }
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
}
