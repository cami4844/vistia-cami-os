using System.Diagnostics;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Vistia.Core;

namespace Vistia.Linux;

public partial class MainWindow : Window
{
    private readonly ServidorLocalLinux _servidor;
    private readonly List<string> _rutas = new();
    private int _indice = -1;
    private bool _navegado;
    private int _carga;

    public MainWindow()
    {
        InitializeComponent();
        _servidor = new ServidorLocalLinux(Path.Combine(AppContext.BaseDirectory, "Assets"));
        AplicarTemaLinux();
        Opened += (_, _) => InicializarWeb();
        Closed += (_, _) => _servidor.Dispose();
        Web.NavigationCompleted += (_, _) => _navegado = true;
        Web.WebMessageReceived += MensajeDelVisor;
        KeyDown += TeclaVentana;
    }

    private void InicializarWeb()
    {
        try
        {
            _servidor.Iniciar();
            Web.Navigate(new Uri(_servidor.Origen + "/viewer.html"));
        }
        catch (Exception ex)
        {
            Registro.Escribir("LINUX WEB inicialización " + ex);
            DetalleArchivo.Text = "No se pudo iniciar NativeWebView: " + ex.Message;
        }
    }

    public void AbrirRutas(IEnumerable<string> rutas)
    {
        foreach (string ruta in rutas)
        {
            try
            {
                string completa = Path.GetFullPath(ruta);
                if ((File.Exists(completa) || Directory.Exists(completa)) && !_rutas.Contains(completa, StringComparer.Ordinal))
                    _rutas.Add(completa);
            }
            catch { }
        }
        if (_rutas.Count == 0) return;
        _indice = _indice < 0 ? 0 : Math.Min(_indice, _rutas.Count - 1);
        MostrarActual();
    }

    private void MostrarActual()
    {
        if (_indice < 0 || _indice >= _rutas.Count) return;
        string ruta = _rutas[_indice];
        int carga = ++_carga;
        _servidor.EstablecerArchivo(ruta);
        NombreArchivo.Text = Path.GetFileName(ruta);
        DetalleArchivo.Text = _rutas.Count > 1 ? $"{_indice + 1} de {_rutas.Count} · Vista previa local" : "Vista previa local";
        ActualizarControles();
        if (_navegado) _ = EnviarEstado(carga);
    }

    private void ActualizarControles()
    {
        BotonAnterior.IsEnabled = BotonSiguiente.IsEnabled = _rutas.Count > 1;
        BotonVolver.IsEnabled = _servidor.PuedeVolver;
        MenuInformacion.IsEnabled = BotonExterno.IsEnabled = _servidor.RutaActual.Length > 0;
        MenuTema.Header = "Tema: " + (_servidor.PreferenciaTema == "auto" ? "automático (" + _servidor.Tema + ")" : _servidor.PreferenciaTema);
    }

    private async Task EnviarEstado(int carga)
    {
        try
        {
            string json = await _servidor.EsperarJsonAsync();
            if (carga != _carga || !_navegado) return;
            using var validacion = JsonDocument.Parse(json);
            await Web.InvokeScript("window.__vistiaRecibir && window.__vistiaRecibir({cmd:'estado',estado:" + json + "})");
        }
        catch (Exception ex) { Registro.Escribir("LINUX estado " + ex.Message); }
    }

    private async void MensajeDelVisor(object? sender, WebMessageReceivedEventArgs e)
    {
        try
        {
            using var doc = JsonDocument.Parse(e.Body ?? "{}");
            var raiz = doc.RootElement;
            string cmd = raiz.GetProperty("cmd").GetString() ?? "";
            switch (cmd)
            {
                case "zip-abrir":
                    _servidor.ZipInterno(raiz.GetProperty("i").GetInt32(), raiz.GetProperty("ext").GetString() ?? "", raiz.GetProperty("nombre").GetString() ?? "");
                    await EnviarEstado(++_carga);
                    break;
                case "zip-volver":
                    _servidor.ZipVolver();
                    await EnviarEstado(++_carga);
                    break;
                case "carpeta-abrir":
                    if (_servidor.CarpetaInterna(raiz.GetProperty("nombre").GetString() ?? "")) await EnviarEstado(++_carga);
                    break;
                case "carpeta-volver":
                    _servidor.CarpetaVolver();
                    await EnviarEstado(++_carga);
                    break;
                case "abrir":
                case "abrir-editor":
                    AbrirExterno();
                    break;
                case "pantalla-completa":
                    WindowState = WindowState == WindowState.FullScreen ? WindowState.Normal : WindowState.FullScreen;
                    break;
                case "abrir-enlace":
                    AbrirEnlace(raiz.TryGetProperty("url", out var enlace) ? enlace.GetString() : "");
                    break;
                case "jserror":
                    Registro.Escribir("LINUX JS " + e.Body);
                    break;
            }
            ActualizarControles();
        }
        catch (Exception ex) { Registro.Escribir("LINUX mensaje " + ex.Message); }
    }

    private async void AbrirArchivo_Click(object? sender, RoutedEventArgs e)
    {
        var archivos = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Abrir con Vistia",
            AllowMultiple = true
        });
        AbrirRutas(archivos.Select(a => a.Path.LocalPath));
    }

    private void Anterior_Click(object? sender, RoutedEventArgs e)
    {
        if (_rutas.Count == 0) return;
        _indice = (_indice - 1 + _rutas.Count) % _rutas.Count;
        MostrarActual();
    }

    private void Siguiente_Click(object? sender, RoutedEventArgs e)
    {
        if (_rutas.Count == 0) return;
        _indice = (_indice + 1) % _rutas.Count;
        MostrarActual();
    }

    private async void Volver_Click(object? sender, RoutedEventArgs e)
    {
        if (_servidor.EnZipInterno) _servidor.ZipVolver();
        else if (_servidor.PuedeVolver) _servidor.CarpetaVolver();
        else return;
        ActualizarControles();
        await EnviarEstado(++_carga);
    }

    private async void Informacion_Click(object? sender, RoutedEventArgs e)
    {
        if (_servidor.RutaActual == "") return;
        var (modo, _) = PreviewRouter.Clasificar(_servidor.RutaActual);
        var campos = await InformacionArchivo.ObtenerAsync(_servidor.RutaActual, modo);
        var ventana = new Window
        {
            Title = "Información · Vistia",
            Width = 620,
            Height = 560,
            Content = new ScrollViewer
            {
                Margin = new Avalonia.Thickness(24),
                Content = new TextBlock
                {
                    Text = string.Join(Environment.NewLine + Environment.NewLine, campos.Select(c => c.Clave + "\n" + c.Valor)),
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap
                }
            }
        };
        await ventana.ShowDialog(this);
    }

    private async void Tema_Click(object? sender, RoutedEventArgs e)
    {
        _servidor.AlternarTema();
        AplicarTemaLinux();
        await EnviarEstado(++_carga);
    }

    private void PantallaCompleta_Click(object? sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.FullScreen ? WindowState.Normal : WindowState.FullScreen;

    private void AplicarTemaLinux()
    {
        bool oscuro = _servidor.Tema == "oscuro";
        RequestedThemeVariant = oscuro ? Avalonia.Styling.ThemeVariant.Dark : Avalonia.Styling.ThemeVariant.Light;
        Resources["PapelVentana"] = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse(oscuro ? "#1F1A16" : "#F7F1E7"));
        Resources["PapelBarra"] = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse(oscuro ? "#2A2420" : "#EFE6D8"));
        Resources["TintaPrincipal"] = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse(oscuro ? "#E8DFD4" : "#2B241C"));
        Resources["TintaSuave"] = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse(oscuro ? "#B3A18F" : "#746252"));
        Resources["LineaVistia"] = new Avalonia.Media.SolidColorBrush(Avalonia.Media.Color.Parse(oscuro ? "#453A30" : "#D9CCBB"));
        ActualizarControles();
    }

    private void TeclaVentana(object? sender, KeyEventArgs e)
    {
        bool ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        if (ctrl && e.Key == Key.O) { AbrirArchivo_Click(sender, new RoutedEventArgs()); e.Handled = true; }
        else if (ctrl && e.Key == Key.I) { Informacion_Click(sender, new RoutedEventArgs()); e.Handled = true; }
        else if (e.Key == Key.Left && _rutas.Count > 1) { Anterior_Click(sender, new RoutedEventArgs()); e.Handled = true; }
        else if (e.Key == Key.Right && _rutas.Count > 1) { Siguiente_Click(sender, new RoutedEventArgs()); e.Handled = true; }
        else if (e.Key == Key.F11) { PantallaCompleta_Click(sender, new RoutedEventArgs()); e.Handled = true; }
    }

    private void AbrirExterno_Click(object? sender, RoutedEventArgs e) => AbrirExterno();

    private static void AbrirEnlace(string? direccion)
    {
        try
        {
            if (!Uri.TryCreate(direccion, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)) return;
            var psi = new ProcessStartInfo("xdg-open") { UseShellExecute = false };
            psi.ArgumentList.Add(uri.AbsoluteUri);
            Process.Start(psi);
        }
        catch (Exception ex) { Registro.Escribir("LINUX enlace externo " + ex.Message); }
    }

    private void AbrirExterno()
    {
        if (_servidor.RutaActual == "") return;
        try
        {
            var psi = new ProcessStartInfo("xdg-open") { UseShellExecute = false };
            psi.ArgumentList.Add(_servidor.RutaActual);
            Process.Start(psi);
        }
        catch (Exception ex) { DetalleArchivo.Text = "No se pudo abrir externamente: " + ex.Message; }
    }
}
