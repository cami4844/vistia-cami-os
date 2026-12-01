using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace Vistia.Linux;

public partial class App : Application
{
    public static string[] RutasIniciales { get; set; } = [];
    private MainWindow? _ventana;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime escritorio)
        {
            _ventana = new MainWindow();
            escritorio.MainWindow = _ventana;
            escritorio.Exit += (_, _) => CanalInstanciaLinux.Detener();
            _ventana.Opened += (_, _) => AbrirRutas(RutasIniciales);
        }
        base.OnFrameworkInitializationCompleted();
    }

    public void AbrirRutas(IEnumerable<string> rutas)
    {
        if (_ventana == null) return;
        _ventana.AbrirRutas(rutas);
        _ventana.Show();
        _ventana.Activate();
    }
}
