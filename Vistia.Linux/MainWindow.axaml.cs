using System.Diagnostics;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Vistia.Core;

namespace Vistia.Linux;

public partial class MainWindow : Window
{
    private readonly ServidorLocalLinux _servidor;
    private readonly List<string> _rutas = new();
    private int _indice = -1;
    private int _carga;
    private bool _navegado;
    private double _zoom = 1.0;

    public MainWindow()
    {
        InitializeComponent();
        _servidor = new ServidorLocalLinux(Path.Combine(AppContext.BaseDirectory, "Assets"));
        AplicarTemaLinux();
        Opened += (_, _) => InicializarWeb();
        Closed += (_, _) => _servidor.Dispose();
        Web.NavigationCompleted += (_, _) => { _navegado = true; _ = EnviarEstado(_carga); };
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
            PonerEstado("No se pudo iniciar el visor: " + ex.Message);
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
        ActualizarCabecera(ruta);
        ActualizarControles();
        if (_navegado) _ = EnviarEstado(carga);
    }

    private void ActualizarCabecera(string ruta)
    {
        Title = Path.GetFileName(ruta) + " · Vistia";
        PonerEstado(_rutas.Count > 1 ? $"{_indice + 1} de {_rutas.Count}" : "Vista previa local");
    }

    private void PonerEstado(string texto)
    {
        PanelEstadoIzq.Children.Clear();
        PanelEstadoIzq.Children.Add(new TextBlock
        {
            Text = texto,
            FontSize = 11,
            Foreground = (IBrush)Resources["TintaSuave"]!
        });
    }

    private void ActualizarControles()
    {
        bool hayArchivo = _servidor.RutaActual.Length > 0;
        BtnAtras.IsEnabled = MiAtras.IsEnabled = _servidor.PuedeAtras;
        BtnAdelante.IsEnabled = MiAdelante.IsEnabled = _servidor.PuedeAdelante;
        BtnSubir.IsEnabled = MiSubir.IsEnabled = _servidor.PuedeSubir;
        BtnInicio.IsEnabled = MiInicio.IsEnabled = _servidor.PuedeAtras || _servidor.PuedeSubir;
        BtnAnteriorArchivo.IsEnabled = MiAnteriorArchivo.IsEnabled = _rutas.Count > 1;
        BtnSiguienteArchivo.IsEnabled = MiSiguienteArchivo.IsEnabled = _rutas.Count > 1;
        BtnVolver.IsEnabled = _servidor.PuedeVolver;
        MiAbrirEditor.IsEnabled = MiAbrirExterno.IsEnabled = MiInformacion.IsEnabled = BtnAbrirExternoEstado.IsEnabled = hayArchivo;
        string pref = _servidor.PreferenciaTema;
        MiTemaAuto.IsChecked = pref == "auto";
        MiTemaClaro.IsChecked = pref == "claro";
        MiTemaOscuro.IsChecked = pref == "oscuro";
        ConstruirMigas();
    }

    private void ConstruirMigas()
    {
        PanelMigas.Children.Clear();
        string nav = _servidor.NavJson;
        if (nav.Length == 0) return;
        try
        {
            using var doc = JsonDocument.Parse(nav);
            var migas = doc.RootElement.GetProperty("migas");
            int total = migas.GetArrayLength();
            int i = 0;
            foreach (var miga in migas.EnumerateArray())
            {
                string texto = miga.GetProperty("t").GetString() ?? "";
                string? ruta = miga.TryGetProperty("ruta", out var r) ? r.GetString() : null;
                bool esActual = i == total - 1;
                if (i > 0)
                {
                    PanelMigas.Children.Add(new TextBlock
                    {
                        Text = "/",
                        FontSize = 12,
                        Foreground = (IBrush)Resources["TintaApagada"]!,
                        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
                    });
                }
                if (!esActual && !string.IsNullOrEmpty(ruta))
                {
                    var boton = new Button
                    {
                        Content = texto,
                        Classes = { "botonIcono" },
                        Padding = new Avalonia.Thickness(6, 2),
                        FontSize = 12,
                        Tag = ruta,
                        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
                    };
                    boton.Click += (_, _) => { if (boton.Tag is string destino) { _servidor.NavRuta(destino); RefrescarTrasNav(); } };
                    PanelMigas.Children.Add(boton);
                }
                else
                {
                    PanelMigas.Children.Add(new TextBlock
                    {
                        Text = texto,
                        FontSize = 12,
                        FontWeight = esActual ? FontWeight.SemiBold : FontWeight.Normal,
                        Foreground = (IBrush)Resources[esActual ? "TintaPrincipal" : "TintaSuave"]!,
                        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
                    });
                }
                i++;
            }
        }
        catch (Exception ex) { Registro.Escribir("LINUX migas " + ex.Message); }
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

    private void RefrescarTrasNav()
    {
        ActualizarCabecera(_servidor.RutaActual);
        ActualizarControles();
        _ = EnviarEstado(++_carga);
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
                case "listo":
                    _ = EnviarEstado(_carga);
                    break;
                case "estado-recibido":
                    break;
                case "nav-atras":
                    _servidor.Atras();
                    RefrescarTrasNav();
                    break;
                case "nav-adelante":
                    _servidor.Adelante();
                    RefrescarTrasNav();
                    break;
                case "nav-subir":
                    _servidor.Subir();
                    RefrescarTrasNav();
                    break;
                case "nav-ruta":
                    _servidor.NavRuta(raiz.TryGetProperty("ruta", out var nr) ? nr.GetString() ?? "" : "");
                    RefrescarTrasNav();
                    break;
                case "zip-abrir":
                    _servidor.ZipInterno(raiz.GetProperty("i").GetInt32(), raiz.GetProperty("ext").GetString() ?? "", raiz.GetProperty("nombre").GetString() ?? "");
                    RefrescarTrasNav();
                    break;
                case "zip-volver":
                case "carpeta-volver":
                    _servidor.ZipVolver();
                    RefrescarTrasNav();
                    break;
                case "abrir-extraido":
                    string copiaExtraida = raiz.TryGetProperty("ruta", out var rc) ? rc.GetString() ?? "" : "";
                    if (!string.IsNullOrWhiteSpace(copiaExtraida) && File.Exists(copiaExtraida))
                    {
                        AbrirRutas(new[] { copiaExtraida });
                        _indice = _rutas.Count - 1;
                        MostrarActual();
                    }
                    break;
                case "carpeta-abrir":
                    if (_servidor.CarpetaInterna(raiz.GetProperty("nombre").GetString() ?? "")) RefrescarTrasNav();
                    break;
                case "abrir":
                case "abrir-editor":
                    AbrirExterno();
                    break;
                case "abrir-enlace":
                    AbrirEnlace(raiz.TryGetProperty("url", out var enlace) ? enlace.GetString() : "");
                    break;
                case "pantalla-completa":
                    AlternarPantallaCompleta();
                    break;
                case "alternar-tema":
                    _servidor.AlternarTema();
                    AplicarTemaLinux();
                    RefrescarTrasNav();
                    break;
                case "jserror":
                    Registro.Escribir("LINUX JS " + e.Body);
                    break;
            }
        }
        catch (Exception ex) { Registro.Escribir("LINUX mensaje " + ex.Message); }
        ActualizarControles();
    }

    // ---------- menú Archivo ----------

    private async void AbrirArchivo_Click(object? sender, RoutedEventArgs e)
    {
        var archivos = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Abrir con Vistia",
            AllowMultiple = true
        });
        AbrirRutas(archivos.Select(a => a.Path.LocalPath));
    }

    private async void AbrirCarpeta_Click(object? sender, RoutedEventArgs e)
    {
        var carpetas = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Abrir carpeta con Vistia",
            AllowMultiple = false
        });
        AbrirRutas(carpetas.Select(c => c.Path.LocalPath));
    }

    private void AbrirEditor_Click(object? sender, RoutedEventArgs e) => AbrirExterno();

    private void AbrirExterno_Click(object? sender, RoutedEventArgs e) => AbrirExterno();

    private void Informacion_Click(object? sender, RoutedEventArgs e) => _ = MostrarInformacionAsync();

    private async Task MostrarInformacionAsync()
    {
        if (_servidor.RutaActual == "") return;
        var (modo, _) = PreviewRouter.Clasificar(_servidor.RutaActual);
        var campos = await InformacionArchivo.ObtenerAsync(_servidor.RutaActual, modo);
        var panel = new StackPanel { Spacing = 14 };
        foreach (var campo in campos)
        {
            panel.Children.Add(new TextBlock
            {
                Text = campo.Clave.ToUpperInvariant(),
                FontSize = 11,
                FontWeight = FontWeight.SemiBold,
                Foreground = (IBrush)Resources["OroAccion"]!
            });
            panel.Children.Add(new TextBox
            {
                Text = campo.Valor,
                IsReadOnly = true,
                TextWrapping = TextWrapping.Wrap,
                AcceptsReturn = true,
                FontSize = 13,
                Background = (IBrush)Resources["GrafitoElevado"]!,
                Foreground = (IBrush)Resources["TintaPrincipal"]!,
                BorderBrush = (IBrush)Resources["BordeSutil"]!
            });
        }
        var ventana = new Window
        {
            Title = "Información · Vistia",
            Width = 620,
            Height = 560,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = (IBrush)Resources["AsfaltoBase"]!,
            Content = new ScrollViewer { Margin = new Avalonia.Thickness(18), Content = panel }
        };
        await ventana.ShowDialog(this);
    }

    private void Cerrar_Click(object? sender, RoutedEventArgs e) => Close();

    private void Salir_Click(object? sender, RoutedEventArgs e) => Close();

    // ---------- menú Navegar ----------

    private void Atras_Click(object? sender, RoutedEventArgs e) { _servidor.Atras(); RefrescarTrasNav(); }

    private void Adelante_Click(object? sender, RoutedEventArgs e) { _servidor.Adelante(); RefrescarTrasNav(); }

    private void Subir_Click(object? sender, RoutedEventArgs e) { _servidor.Subir(); RefrescarTrasNav(); }

    private void Inicio_Click(object? sender, RoutedEventArgs e)
    {
        if (_rutas.Count == 0) return;
        if (_indice == 0 && !_servidor.PuedeAtras) return;
        _indice = 0;
        MostrarActual();
    }

    private void Volver_Click(object? sender, RoutedEventArgs e)
    {
        if (_servidor.PuedeAtras) { _servidor.ZipVolver(); RefrescarTrasNav(); }
    }

    private void AnteriorArchivo_Click(object? sender, RoutedEventArgs e)
    {
        if (_rutas.Count == 0) return;
        _indice = (_indice - 1 + _rutas.Count) % _rutas.Count;
        MostrarActual();
    }

    private void SiguienteArchivo_Click(object? sender, RoutedEventArgs e)
    {
        if (_rutas.Count == 0) return;
        _indice = (_indice + 1) % _rutas.Count;
        MostrarActual();
    }

    // ---------- menú Ver ----------

    private void TemaAuto_Click(object? sender, RoutedEventArgs e) { _servidor.EstablecerTema("auto"); AplicarTemaLinux(); RefrescarTrasNav(); }

    private void TemaClaro_Click(object? sender, RoutedEventArgs e) { _servidor.EstablecerTema("claro"); AplicarTemaLinux(); RefrescarTrasNav(); }

    private void TemaOscuro_Click(object? sender, RoutedEventArgs e) { _servidor.EstablecerTema("oscuro"); AplicarTemaLinux(); RefrescarTrasNav(); }

    private void ZoomMas_Click(object? sender, RoutedEventArgs e) => AplicarZoom(_zoom * 1.15);

    private void ZoomMenos_Click(object? sender, RoutedEventArgs e) => AplicarZoom(_zoom / 1.15);

    private void ZoomReset_Click(object? sender, RoutedEventArgs e) => AplicarZoom(1.0);

    private async void AplicarZoom(double valor)
    {
        _zoom = Math.Clamp(valor, 0.25, 5);
        try { await Web.InvokeScript("document.body && (document.body.style.zoom='" + _zoom.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + "')"); }
        catch (Exception ex) { Registro.Escribir("LINUX zoom " + ex.Message); }
    }

    private void PantallaCompleta_Click(object? sender, RoutedEventArgs e) => AlternarPantallaCompleta();

    private void AlternarPantallaCompleta() =>
        WindowState = WindowState == WindowState.FullScreen ? WindowState.Normal : WindowState.FullScreen;

    private void BarraMenu_Click(object? sender, RoutedEventArgs e)
    {
        BarraMenu.IsVisible = MiBarraMenu.IsChecked == true;
    }

    // ---------- menú Imagen ----------

    private void EnviarImagenTransform(string accion) => _ = EnviarMensajeVisor("{cmd:'imagen-transform',accion:'" + accion + "'}");

    private async Task EnviarMensajeVisor(string json)
    {
        try { await Web.InvokeScript("window.__vistiaRecibir && window.__vistiaRecibir(" + json + ")"); }
        catch (Exception ex) { Registro.Escribir("LINUX imagen-transform " + ex.Message); }
    }

    private void RotarIzq_Click(object? sender, RoutedEventArgs e) => EnviarImagenTransform("izquierda");
    private void RotarDer_Click(object? sender, RoutedEventArgs e) => EnviarImagenTransform("derecha");
    private void VoltearH_Click(object? sender, RoutedEventArgs e) => EnviarImagenTransform("horizontal");
    private void VoltearV_Click(object? sender, RoutedEventArgs e) => EnviarImagenTransform("vertical");
    private void Ajustar_Click(object? sender, RoutedEventArgs e) => AplicarZoom(1.0);
    private void TamañoReal_Click(object? sender, RoutedEventArgs e) => AplicarZoom(1.0);

    // ---------- menú Ayuda ----------

    private void AcercaDe_Click(object? sender, RoutedEventArgs e)
    {
        string version = typeof(MainWindow).Assembly.GetName().Version?.ToString(3) ?? "1.3";
        var ventana = new Window
        {
            Title = "Acerca de Vistia",
            SizeToContent = SizeToContent.WidthAndHeight,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = (IBrush)Resources["AsfaltoBase"]!,
            CanResize = false
        };
        var panel = new StackPanel { Margin = new Avalonia.Thickness(28), Spacing = 8 };
        panel.Children.Add(new TextBlock
        {
            Text = "Vistia " + version,
            FontFamily = new FontFamily("Bahnschrift, Segoe UI"),
            FontSize = 22,
            FontWeight = FontWeight.Bold,
            Foreground = (IBrush)Resources["TintaPrincipal"]!
        });
        panel.Children.Add(new TextBlock
        {
            Text = "Visor universal local · Powered by Cami-OS",
            FontSize = 13,
            Foreground = (IBrush)Resources["TintaSuave"]!
        });
        panel.Children.Add(new TextBlock
        {
            Text = "Todo se procesa en tu equipo: sin internet, sin telemetría, sin subir nada.",
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Foreground = (IBrush)Resources["TintaSuave"]!
        });
        ventana.Content = panel;
        _ = ventana.ShowDialog(this);
    }

    private void Atajos_Click(object? sender, RoutedEventArgs e)
    {
        string[] filas =
        {
            "Ctrl+O · Abrir archivo", "Ctrl+Shift+O · Abrir carpeta", "Ctrl+E · Abrir en editor",
            "Ctrl+I · Información del archivo", "Alt+← / Alt+→ · Atrás / Adelante",
            "Alt+↑ · Subir nivel", "Ctrl+← / Ctrl+→ · Archivo anterior / siguiente",
            "Ctrl++ / Ctrl+- · Zoom", "Ctrl+0 · Zoom restablecido", "F11 · Pantalla completa", "F1 · Atajos"
        };
        var panel = new StackPanel { Margin = new Avalonia.Thickness(24), Spacing = 4 };
        foreach (var fila in filas)
            panel.Children.Add(new TextBlock { Text = fila, FontSize = 13, Foreground = (IBrush)Resources["TintaPrincipal"]! });
        var ventana = new Window
        {
            Title = "Atajos de teclado · Vistia",
            SizeToContent = SizeToContent.WidthAndHeight,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = (IBrush)Resources["AsfaltoBase"]!,
            CanResize = false
        };
        ventana.Content = panel;
        _ = ventana.ShowDialog(this);
    }

    private void VerRegistro_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (File.Exists(Registro.RutaRegistro)) AbrirExternoRuta(Registro.RutaRegistro);
            else PonerEstado("El registro todavía no tiene entradas");
        }
        catch (Exception ex) { PonerEstado("Registro: " + ex.Message); }
    }

    private void CarpetaConfig_Click(object? sender, RoutedEventArgs e)
    {
        try { AbrirExternoRuta(CoreRegistroCarpeta()); }
        catch (Exception ex) { PonerEstado("Config: " + ex.Message); }
    }

    private static string CoreRegistroCarpeta() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Vistia");

    private static void AbrirExternoRuta(string ruta)
    {
        var psi = new ProcessStartInfo("xdg-open") { UseShellExecute = false };
        psi.ArgumentList.Add(ruta);
        Process.Start(psi);
    }

    // ---------- tema ----------

    private void AplicarTemaLinux()
    {
        bool oscuro = _servidor.Tema == "oscuro";
        RequestedThemeVariant = oscuro ? ThemeVariant.Dark : ThemeVariant.Light;
        if (oscuro)
        {
            Resources["AsfaltoBase"] = new SolidColorBrush(Color.Parse("#0D0E0F"));
            Resources["GrafitoSuperficie"] = new SolidColorBrush(Color.Parse("#15171A"));
            Resources["GrafitoElevado"] = new SolidColorBrush(Color.Parse("#1C1F23"));
            Resources["TintaPrincipal"] = new SolidColorBrush(Color.Parse("#F3F4F1"));
            Resources["TintaSuave"] = new SolidColorBrush(Color.Parse("#A8ACB3"));
            Resources["TintaApagada"] = new SolidColorBrush(Color.Parse("#6B7078"));
            Resources["BordeSutil"] = new SolidColorBrush(Color.Parse("#2A2E33"));
            Resources["BordeFuerte"] = new SolidColorBrush(Color.Parse("#3A3F47"));
        }
        else
        {
            Resources["AsfaltoBase"] = new SolidColorBrush(Color.Parse("#F3F4F1"));
            Resources["GrafitoSuperficie"] = new SolidColorBrush(Color.Parse("#FFFFFF"));
            Resources["GrafitoElevado"] = new SolidColorBrush(Color.Parse("#FAFAFA"));
            Resources["TintaPrincipal"] = new SolidColorBrush(Color.Parse("#2B241C"));
            Resources["TintaSuave"] = new SolidColorBrush(Color.Parse("#6B5E4E"));
            Resources["TintaApagada"] = new SolidColorBrush(Color.Parse("#9B8F7E"));
            Resources["BordeSutil"] = new SolidColorBrush(Color.Parse("#D9CCBB"));
            Resources["BordeFuerte"] = new SolidColorBrush(Color.Parse("#C8B8A3"));
        }
        Background = (IBrush)Resources["AsfaltoBase"]!;
        ActualizarControles();
    }

    // ---------- teclado ----------

    private void TeclaVentana(object? sender, KeyEventArgs e)
    {
        bool ctrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
        bool alt = e.KeyModifiers.HasFlag(KeyModifiers.Alt);
        bool shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        if (ctrl && shift && e.Key == Key.O) { AbrirCarpeta_Click(sender, new RoutedEventArgs()); e.Handled = true; }
        else if (ctrl && e.Key == Key.O) { AbrirArchivo_Click(sender, new RoutedEventArgs()); e.Handled = true; }
        else if (ctrl && e.Key == Key.E && shift) { AbrirExterno_Click(sender, new RoutedEventArgs()); e.Handled = true; }
        else if (ctrl && e.Key == Key.E) { AbrirEditor_Click(sender, new RoutedEventArgs()); e.Handled = true; }
        else if (ctrl && e.Key == Key.I) { Informacion_Click(sender, new RoutedEventArgs()); e.Handled = true; }
        else if (ctrl && e.Key == Key.W) { Cerrar_Click(sender, new RoutedEventArgs()); e.Handled = true; }
        else if (alt && e.Key == Key.Left) { Atras_Click(sender, new RoutedEventArgs()); e.Handled = true; }
        else if (alt && e.Key == Key.Right) { Adelante_Click(sender, new RoutedEventArgs()); e.Handled = true; }
        else if (alt && e.Key == Key.Up) { Subir_Click(sender, new RoutedEventArgs()); e.Handled = true; }
        else if (ctrl && e.Key == Key.Left) { AnteriorArchivo_Click(sender, new RoutedEventArgs()); e.Handled = true; }
        else if (ctrl && e.Key == Key.Right) { SiguienteArchivo_Click(sender, new RoutedEventArgs()); e.Handled = true; }
        else if (e.Key == Key.Home) { Inicio_Click(sender, new RoutedEventArgs()); e.Handled = true; }
        else if (e.Key == Key.F11) { AlternarPantallaCompleta(); e.Handled = true; }
        else if (e.Key == Key.F1) { Atajos_Click(sender, new RoutedEventArgs()); e.Handled = true; }
        else if (ctrl && (e.Key == Key.Add || e.Key == Key.OemPlus)) { ZoomMas_Click(sender, new RoutedEventArgs()); e.Handled = true; }
        else if (ctrl && (e.Key == Key.Subtract || e.Key == Key.OemMinus)) { ZoomMenos_Click(sender, new RoutedEventArgs()); e.Handled = true; }
        else if (ctrl && e.Key == Key.D0) { ZoomReset_Click(sender, new RoutedEventArgs()); e.Handled = true; }
    }

    private void AbrirEnlace(string? direccion)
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
        try { AbrirExternoRuta(_servidor.RutaActual); }
        catch (Exception ex) { PonerEstado("No se pudo abrir externamente: " + ex.Message); }
    }
}
