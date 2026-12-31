using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Color = System.Windows.Media.Color;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using Vistia.Core;

namespace Vistia;

public partial class PreviewWindow : Window
{
    private readonly VistaController _controlador;
    private readonly ServidorAssets _servidor;
    private readonly Config _config;
    private readonly DispatcherTimer _relojMeta = new() { Interval = TimeSpan.FromMilliseconds(500) };

    private ModoVista _modo = ModoVista.Tarjeta;
    private int _cargaId;
    private double _escala = 1.0;
    private int _versionNavegacion;
    private bool _navegado;
    private bool _navegacionCancelada;
    private bool _fijado;
    private bool _vistaAlterna;
    private bool _dividiendo;
    private string _rutaActual = "";
    private string _metaBase = "";
    private VentanaInfo? _info;
    private readonly bool _mantenerVisibleQa = Environment.GetEnvironmentVariable("VISTIA_QA_VISIBLE") == "1";
    private bool _vistaRealMostrada;
    private bool _pipActivo;
    private bool _ajustandoVentana;
    private bool _ajusteAspectoPermitido = true;
    private bool _menuNativoAbierto;
    private int _giroImagen;
    private bool _imagenOriginal;
    private bool _reflejoHorizontal;
    private bool _reflejoVertical;
    private bool _skinMinecraftPosible;
    private bool _enSkinMinecraft;
    private int _indiceMostrado;
    private int _totalMostrado;
    private bool _navegableMostrado;
    private bool _cerrando;
    private bool _cerrada;

    public bool Fijado => _fijado;
    public bool VisibleReal => _vistaRealMostrada && IsVisible;
    public bool NucleoListo => Web.CoreWebView2 != null;

    public PreviewWindow(VistaController controlador, ServidorAssets servidor, Config config)
    {
        InitializeComponent();
        _controlador = controlador;
        _servidor = servidor;
        _config = config;
        // El HWND se crea aquí para que el gancho global reconozca la vista desde el inicio.
        SourceInitialized += (_, _) => ConectarHandleVista();
        var helper = new WindowInteropHelper(this);
        helper.EnsureHandle();
        if (EntradaTeclado.VistaHandle == IntPtr.Zero) EntradaTeclado.VistaHandle = helper.Handle;
        foreach (var menu in new[] { BVista.ContextMenu, BImagen.ContextMenu, CMArchivo, CMNavegar, CMVer, CMImagen, CMAyuda })
        {
            if (menu == null) continue;
            menu.Opened += (_, _) => _menuNativoAbierto = true;
            menu.Closed += (_, _) => _menuNativoAbierto = false;
        }
        AplicarTema();
        _relojMeta.Tick += (_, _) => RefrescarMetaMedia();
        SizeChanged += (_, _) =>
        {
            if (!_ajustandoVentana) _ajusteAspectoPermitido = false;
            if (Web.Visibility == Visibility.Visible)
            {
                Dispatcher.BeginInvoke(() =>
                {
                    if (_cerrada) return;
                    Web.UpdateLayout();
                    Web.InvalidateVisual();
                }, DispatcherPriority.Render);
            }
        };
        // El cierre puede empezar por Alt+F4, por el proceso del navegador o
        // desde el controlador. Marcar _cerrando desde Closing evita que un
        // Deactivated tardío toque la ventana mientras WPF ya la está cerrando.
        Closing += (_, _) =>
        {
            ServidorAssets.Registrar("VENTANA Closing");
            _cerrando = true;
            _vistaRealMostrada = false;
        };
        Closed += (_, _) =>
        {
            ServidorAssets.Registrar("VENTANA Closed");
            _cerrando = true;
            _cerrada = true;
            _cargaId++;
            _vistaRealMostrada = false;
            _navegado = false;
            _relojMeta.Stop();
            if (EntradaTeclado.VistaHandle == new WindowInteropHelper(this).Handle) EntradaTeclado.VistaHandle = IntPtr.Zero;
            if (_info != null)
            {
                var info = _info;
                _info = null;
                try { info.Close(); } catch { }
            }
            // No conservar una superficie usada: cada apertura crea otra limpia.
            try { Web.Dispose(); } catch { }
        };
        // QuickLook: la vista se cierra sola al hacer clic fuera (perder el foco);
        // la aplicación queda en la bandeja y el espacio vuelve a abrirla.
        Deactivated += (_, _) =>
        {
            ServidorAssets.Registrar("DEACTIVATED vistaMostrada=" + _vistaRealMostrada + " cargada=" + IsLoaded +
                " fijado=" + _fijado + " menu=" + _menuNativoAbierto + " info=" + (_info != null) + " pip=" + _pipActivo +
                " qa=" + _mantenerVisibleQa + " cerrando=" + _cerrando);
            // Copiar, consultar Info o pasar a otra app no debe cerrar una vista fijada.
            // _cerrando evita la reentrada Deactivated → Cerrar → Close mientras se cierra.
            if (_cerrando || _cerrada) return;
            if (_vistaRealMostrada && IsLoaded && !_fijado && !_menuNativoAbierto && _info == null && !_pipActivo && !_mantenerVisibleQa)
            {
                try { _controlador.Cerrar(); }
                catch (Exception ex) { ServidorAssets.Registrar("DEACTIVATED cierre: " + ex.Message); }
            }
        };
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _cerrando = true;
        _vistaRealMostrada = false;
        base.OnClosing(e);
    }

    private void ConectarHandleVista()
    {
        if (_cerrada) return;
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        EntradaTeclado.VistaHandle = hwnd;
        if (hwnd != IntPtr.Zero)
        {
            var fuente = HwndSource.FromHwnd(hwnd);
            fuente?.AddHook(WndProcVista);
        }
    }

    private IntPtr WndProcVista(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WmXButtonDown = 0x020B;
        if (msg == WmXButtonDown && !_cerrando && !_cerrada)
        {
            int boton = (int)((wParam.ToInt64() >> 16) & 0xFFFF);
            if (boton == 1) { _controlador.Atras(); handled = true; }
            else if (boton == 2) { _controlador.Adelante(); handled = true; }
        }
        return IntPtr.Zero;
    }

    /// <summary>Crea el entorno WebView2 una sola vez y conecta el servidor local.</summary>
    public async System.Threading.Tasks.Task InicializarAsync()
    {
        if (_cerrada || _cerrando) return;
        if (Web.CoreWebView2 != null) return;
        ServidorAssets.Registrar("INIT inicio");
        string carpetaUsuario = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vistia", "WebView2");
        // Variable propia de QA: no reenviar WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS
        // (el entorno de WebView2 lo lee por su cuenta y duplicarlo rompe el inicio).
        string cdp = (Environment.GetEnvironmentVariable("VISTIA_CDP_PUERTO") ?? "").Trim();
        bool usarCdp = int.TryParse(cdp, out int puertoCdp) && puertoCdp >= 1 && puertoCdp <= 65535;
        string extraNavegador = usarCdp ? " --remote-debugging-port=" + puertoCdp : "";
        // Con CDP se usa una carpeta de datos propia: el navegador en ejecución de
        // la instancia instalada no admite argumentos distintos (0x8007139F).
        if (usarCdp) carpetaUsuario += "-qa-" + puertoCdp;
        var opciones = new Microsoft.Web.WebView2.Core.CoreWebView2EnvironmentOptions
        {
            AdditionalBrowserArguments = "--autoplay-policy=no-user-gesture-required" + extraNavegador
        };
        Microsoft.Web.WebView2.Core.CoreWebView2Environment env;
        try
        {
            env = await Microsoft.Web.WebView2.Core.CoreWebView2Environment.CreateAsync(null, carpetaUsuario, opciones);
        }
        catch (Exception ex)
        {
            ServidorAssets.Registrar("INIT entorno error: " + ex.Message);
            throw;
        }
        if (_cerrada || _cerrando) return; // la ventana se cerró mientras se creaba el entorno
        CoreWebView2EnvironmentWrapper.Actual = env;
        ServidorAssets.Registrar("INIT entorno creado, esperando navegador");

        // El control WebView2 necesita HWND: mostrar la ventana UNA vez fuera de
        // pantalla (sin robar foco) para que el navegador pueda engancharse.
        if (!IsLoaded)
        {
            if (_cerrada || _cerrando) return;
            Left = -32000; Top = 0;
            ShowActivated = false;
            Show();
            ServidorAssets.Registrar("INIT ventana pre-mostrada fuera de pantalla");
        }

        // Si otra instancia recién muerta aún suelta la carpeta de datos, reintenta
        for (int intento = 1; ; intento++)
        {
            if (_cerrada || _cerrando) return;
            try
            {
                await Web.EnsureCoreWebView2Async(env);
                break;
            }
            catch (Exception ex) when (intento < 5)
            {
                ServidorAssets.Registrar("INIT reintento " + intento + ": " + ex.Message);
                await System.Threading.Tasks.Task.Delay(1500);
                if (_cerrada || _cerrando) return;
            }
        }
        if (_cerrada || _cerrando) return;
        Hide();
        ServidorAssets.Registrar("INIT navegador listo");
        var nucleo = Web.CoreWebView2;
        if (nucleo == null) return;
        _servidor.Conectar(nucleo);
        nucleo.Settings.AreDefaultContextMenusEnabled = false;
        nucleo.Settings.IsStatusBarEnabled = false;
        nucleo.Settings.IsZoomControlEnabled = false;
        nucleo.Settings.AreDevToolsEnabled = false;
        nucleo.Settings.AreBrowserAcceleratorKeysEnabled = false;
        nucleo.NewWindowRequested += NuevaVentanaSolicitada;
        nucleo.WebMessageReceived += MensajeDelVisor;
        nucleo.NavigationStarting += NavegacionIniciada;
        nucleo.NavigationCompleted += NavegacionCompletada;
        nucleo.ProcessFailed += ProcesoNavegadorFallido;
        AplicarTema();
    }

    private static bool EsUrlVisor(string? direccion)
    {
        return Uri.TryCreate(direccion, UriKind.Absolute, out var uri) &&
               uri.Scheme == Uri.UriSchemeHttps &&
               string.Equals(uri.Host, "vistia.local", StringComparison.OrdinalIgnoreCase) &&
               string.Equals(uri.AbsolutePath, "/viewer.html", StringComparison.OrdinalIgnoreCase);
    }

    private void NavegacionIniciada(object? s, Microsoft.Web.WebView2.Core.CoreWebView2NavigationStartingEventArgs e)
    {
        if (_cerrando || _cerrada) { e.Cancel = true; return; }
        ServidorAssets.Registrar("NAV-INICIO " + e.Uri);
        if (!EsUrlVisor(e.Uri))
        {
            // Un enlace dentro de Markdown/HTML no debe sustituir el visor: eso
            // dejaba una página externa o una superficie negra sin canal de estado.
            e.Cancel = true;
            _navegacionCancelada = true;
            ServidorAssets.Registrar("NAV-EXTERNA cancelada; se conserva el visor");
            AbrirEnlaceExterno(e.Uri);
            return;
        }
        _navegacionCancelada = false;
        _navegado = false;
        Cargando.Text = "Cargando vista...";
        Cargando.Visibility = Visibility.Visible;
    }

    private void NavegacionCompletada(object? s, Microsoft.Web.WebView2.Core.CoreWebView2NavigationCompletedEventArgs e)
    {
        ServidorAssets.Registrar("NAV-FIN ok=" + e.IsSuccess + " " + (e.IsSuccess ? "" : e.WebErrorStatus));
        if (_cerrando || _cerrada) return;
        if (_navegacionCancelada)
        {
            _navegacionCancelada = false;
            return;
        }
        _navegado = e.IsSuccess && EsUrlVisor(Web.Source?.AbsoluteUri);
        if (!_navegado && _vistaRealMostrada)
        {
            Web.Visibility = Visibility.Collapsed;
            Cargando.Text = "No se pudo cargar el visor. Cierra y vuelve a abrir la vista.";
            Cargando.Visibility = Visibility.Visible;
        }
    }

    private void ProcesoNavegadorFallido(object? s, Microsoft.Web.WebView2.Core.CoreWebView2ProcessFailedEventArgs e)
    {
        ServidorAssets.Registrar("WEBVIEW-PROCESO fallo=" + e.ProcessFailedKind);
        _navegado = false;
        if (_cerrando || _cerrada) return;
        // Aviso honesto antes de que el controlador libere esta instancia; la próxima
        // apertura crea WebView2 de nuevo en vez de reutilizar un proceso muerto.
        try
        {
            Cargando.Text = "El motor de vista se detuvo. Vuelve a abrir el archivo para intentarlo de nuevo.";
            Cargando.Visibility = Visibility.Visible;
        }
        catch { }
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (_cerrando || _cerrada) return;
            try { _controlador.Cerrar(); }
            catch (Exception ex) { ServidorAssets.Registrar("WEBVIEW-PROCESO cierre: " + ex.Message); }
        }), DispatcherPriority.Background);
    }

    private void NuevaVentanaSolicitada(object? s, Microsoft.Web.WebView2.Core.CoreWebView2NewWindowRequestedEventArgs e)
    {
        e.Handled = true;
        AbrirEnlaceExterno(e.Uri);
    }

    private static void AbrirEnlaceExterno(string? direccion)
    {
        try
        {
            if (!Uri.TryCreate(direccion, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
                string.Equals(uri.Host, "vistia.local", StringComparison.OrdinalIgnoreCase)) return;
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception ex) { ServidorAssets.Registrar("ENLACE externo: " + ex.Message); }
    }

    private void MensajeDelVisor(object? s, Microsoft.Web.WebView2.Core.CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (_cerrando || _cerrada) return;
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(e.WebMessageAsJson);
            var raiz = doc.RootElement;
            string cmd = raiz.GetProperty("cmd").GetString() ?? "";
            switch (cmd)
            {
                case "listo":
                    Cargando.Text = "Cargando vista...";
                    Cargando.Visibility = Visibility.Hidden;
                    if (_modo != ModoVista.ImagenNativa)
                    {
                        Web.Visibility = Visibility.Visible;
                        // La vista web toma el foco del teclado: ←/→, F11, Ctrl+… y el
                        // reproductor funcionan sin necesitar un clic previo dentro.
                        try { Web.Focus(); } catch { }
                    }
                    ServidorAssets.Registrar("LISTO");
                    break;
                case "estado-recibido":
                    ServidorAssets.Registrar("ESTADO-MSG recibido " + e.WebMessageAsJson);
                    break;
                case "jserror":
                    ServidorAssets.Registrar("JS " + e.WebMessageAsJson);
                    if (Cargando.Visibility == Visibility.Visible)
                    {
                        Web.Visibility = Visibility.Collapsed;
                        Cargando.Text = "No se pudo mostrar el contenido. Prueba otro archivo o vuelve a abrir la vista.";
                    }
                    break;
                case "foco-interactivo":
                    EntradaTeclado.InteractivoEnVisor = raiz.TryGetProperty("valor", out var interactivo) && interactivo.GetBoolean();
                    EntradaTeclado.TextoEnVisor = raiz.TryGetProperty("texto", out var texto) ? texto.GetBoolean() : EntradaTeclado.InteractivoEnVisor;
                    break;
                case "abrir":
                    _controlador.AbrirConApp();
                    break;
                case "abrir-editor":
                    try
                    {
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("code", "\"" + _rutaActual + "\"") { UseShellExecute = true });
                    }
                    catch (Exception ex)
                    {
                        ServidorAssets.Registrar("EDITOR " + ex.Message);
                        _controlador.AbrirConApp();
                    }
                    break;
                case "abrir-enlace":
                    AbrirEnlaceExterno(raiz.TryGetProperty("url", out var enlace) ? enlace.GetString() : "");
                    break;
                case "zip-abrir":
                    _controlador.ZipInterno(raiz.GetProperty("i").GetInt32(),
                        raiz.GetProperty("ext").GetString() ?? "",
                        raiz.GetProperty("nombre").GetString() ?? "");
                    break;
                case "zip-volver":
                    _controlador.ZipVolver();
                    break;
                case "abrir-extraido":
                    string copia = raiz.TryGetProperty("ruta", out var rutaCopia) ? rutaCopia.GetString() ?? "" : "";
                    if (!string.IsNullOrWhiteSpace(copia) && File.Exists(copia)) _controlador.AbrirRutaDirecta(copia);
                    break;
                case "carpeta-abrir":
                    _controlador.CarpetaInterna(raiz.GetProperty("nombre").GetString() ?? "");
                    break;
                case "carpeta-volver":
                    _controlador.CarpetaVolver();
                    break;
                case "nav-atras":
                    _controlador.Atras();
                    break;
                case "nav-adelante":
                    _controlador.Adelante();
                    break;
                case "nav-subir":
                    _controlador.Subir();
                    break;
                case "nav-ruta":
                    _controlador.NavRuta(raiz.TryGetProperty("ruta", out var rutaNav) ? rutaNav.GetString() ?? "" : "");
                    break;
                case "alternar-tema":
                    _controlador.AlternarTema();
                    break;
                case "pip-estado":
                    _pipActivo = raiz.TryGetProperty("valor", out var pip) && pip.GetBoolean();
                    break;
                case "pantalla-completa":
                    AlternarPantallaCompleta();
                    break;
                case "atajo":
                    AtajoDesdeVisor(raiz.TryGetProperty("accion", out var accionAtajo) ? accionAtajo.GetString() ?? "" : "");
                    break;
            }
        }
        catch (Exception ex) { ServidorAssets.Registrar("MENSAJE " + ex.Message); }
    }

    /// <summary>Atajos que llegan del teclado dentro del visor WebView2 (allí WPF no ve las teclas).</summary>
    private void AtajoDesdeVisor(string accion)
    {
        if (_cerrando || _cerrada) return;
        switch (accion)
        {
            case "fijar": AlternarFijado(); break;
            case "info": AbrirInformacion(); break;
            case "editor": AbrirEditor(); break;
            case "pantalla-completa": AlternarPantallaCompleta(); break;
            case "zoom-mas": CambiarZoom(1.15); break;
            case "zoom-menos": CambiarZoom(1 / 1.15); break;
            case "zoom-reset": RestablecerZoom(); break;
            case "anterior": _controlador.Navegar(-1); break;
            case "siguiente": _controlador.Navegar(1); break;
            case "enter":
                _controlador.AbrirConApp();
                if (!_fijado) _controlador.Cerrar();
                break;
        }
    }

    /// <summary>Envía al visor el estado de navegación (atrás/adelante/migas) sin recargar.</summary>
    public void ActualizarNav(string navJson)
    {
        if (_cerrando || _cerrada || string.IsNullOrEmpty(navJson)) return;
        try
        {
            bool puedeAtras = false, puedeAdelante = false, puedeSubir = false;
            using (var doc = System.Text.Json.JsonDocument.Parse(navJson))
            {
                if (doc.RootElement.TryGetProperty("puedeAtras", out var pa)) puedeAtras = pa.ValueKind == System.Text.Json.JsonValueKind.True;
                if (doc.RootElement.TryGetProperty("puedeAdelante", out var pd)) puedeAdelante = pd.ValueKind == System.Text.Json.JsonValueKind.True;
                if (doc.RootElement.TryGetProperty("puedeSubir", out var ps)) puedeSubir = ps.ValueKind == System.Text.Json.JsonValueKind.True;
            }
            BAtras.IsEnabled = puedeAtras;
            BAdelante.IsEnabled = puedeAdelante;
            MNAtras.IsEnabled = puedeAtras;
            MNDelante.IsEnabled = puedeAdelante;
            MNSubir.IsEnabled = puedeSubir;
            if (!_navegado || Web.CoreWebView2 == null) return;
            Web.CoreWebView2.PostWebMessageAsJson("{\"cmd\":\"nav\",\"nav\":" + navJson + "}");
        }
        catch (Exception ex) { ServidorAssets.Registrar("NAV-MSG EXCEPCION: " + ex.Message); }
    }

    private void Atras_Click(object sender, RoutedEventArgs e) => _controlador.Atras();
    private void Adelante_Click(object sender, RoutedEventArgs e) => _controlador.Adelante();

    /// <summary>Manda el estado DIRECTO ya publicado (zip interno) al visor sin esperar.</summary>
    public void EnviarEstadoAhora()
    {
        try
        {
            if (_cerrando || _cerrada) return;
            if (!_navegado || Web.CoreWebView2 == null)
            {
                ServidorAssets.Registrar("ESTADO-MSG omitido: el visor no está listo");
                return;
            }
            string json = _servidor.JsonActual;
            if (!string.IsNullOrEmpty(json))
            {
                using var comprobacion = System.Text.Json.JsonDocument.Parse(json);
                Web.Visibility = Visibility.Collapsed;
                Cargando.Text = "Cargando vista...";
                Cargando.Visibility = Visibility.Visible;
                Web.CoreWebView2.PostWebMessageAsJson("{\"cmd\":\"estado\",\"estado\":" + json + "}");
            }
        }
        catch (Exception ex)
        {
            ServidorAssets.Registrar("ESTADO-MSG EXCEPCION: " + ex.Message);
            Cargando.Text = "No se pudo preparar la vista. Vuelve a abrir el archivo.";
            Cargando.Visibility = Visibility.Visible;
        }
    }

    /// <summary>Manda el estado tras esperar la generación (regreso al comprimido).</summary>
    public async System.Threading.Tasks.Task EnviarEstadoJson()
    {
        try
        {
            await _servidor.EsperarJsonAsync();
            EnviarEstadoAhora();
        }
        catch { }
    }

    // Paleta Asfalto / Lienzo: oscuro grafito con dorado; claro lienzo con tinta.
    private static readonly Color Tinta = Color.FromRgb(0x2B, 0x24, 0x1C);
    private static readonly Color Dorado = Color.FromRgb(0xFF, 0xC9, 0x3C);
    private static readonly Color Asfalto = Color.FromRgb(0x0D, 0x0E, 0x0F);

    public void RefrescarTemaVisual()
    {
        if (_cerrando || _cerrada) return;
        try { AplicarTema(); } catch (Exception ex) { ServidorAssets.Registrar("TEMA EXCEPCION: " + ex.Message); }
    }

    private void AplicarTema()
    {
        if (_cerrando || _cerrada) return;
        bool oscuro = _config.TemaEfectivo == "oscuro";
        var fondo = new SolidColorBrush(oscuro ? Asfalto : Color.FromRgb(0xF3, 0xF4, 0xF1));
        var barra = new SolidColorBrush(oscuro ? Color.FromRgb(0x16, 0x18, 0x1B) : Color.FromRgb(0xFA, 0xFB, 0xF8));
        var panel = new SolidColorBrush(oscuro ? Color.FromRgb(0x1D, 0x20, 0x24) : Color.FromRgb(0xFF, 0xFF, 0xFF));
        var menu = new SolidColorBrush(oscuro ? Color.FromRgb(0x15, 0x17, 0x1A) : Color.FromRgb(0xFC, 0xFC, 0xFA));
        var linea = new SolidColorBrush(oscuro ? Color.FromRgb(0x2C, 0x31, 0x37) : Color.FromRgb(0xD3, 0xD7, 0xCE));
        var tinta = new SolidColorBrush(oscuro ? Color.FromRgb(0xF4, 0xF1, 0xEA) : Tinta);
        var suave = new SolidColorBrush(oscuro ? Color.FromRgb(0x9A, 0xA3, 0xAD) : Color.FromRgb(0x62, 0x6A, 0x64));
        var acento = new SolidColorBrush(Dorado);
        var acentoTexto = new SolidColorBrush(oscuro ? Dorado : Color.FromRgb(0x7A, 0x56, 0x00));
        Marco.Background = fondo;
        Background = fondo; // color sólido: evita destellos y transparencia negra en WebView2
        Zona.Background = fondo;
        Web.DefaultBackgroundColor = System.Drawing.Color.FromArgb(255, fondo.Color.R, fondo.Color.G, fondo.Color.B);
        Marco.BorderBrush = linea;
        Barra.Background = barra;
        Barra.BorderBrush = linea;
        BarraMenu.Background = menu;
        BarraMenu.BorderBrush = linea;
        TMarcaMenu.Foreground = suave;
        MenuFondoRecurso(menu, linea);
        TNombre.Foreground = tinta;
        TMeta.Foreground = suave;
        TPos.Foreground = suave;
        Cargando.Foreground = suave;
        AcentoBarra.Background = acento;
        Resources["BotonFondo"] = panel;
        Resources["BotonTexto"] = tinta;
        Resources["BotonLinea"] = linea;
        Resources["BotonHover"] = new SolidColorBrush(oscuro ? Color.FromRgb(0x26, 0x2A, 0x30) : Color.FromRgb(0xEE, 0xF0, 0xEA));
        Resources["BotonPresion"] = new SolidColorBrush(oscuro ? Color.FromRgb(0x33, 0x38, 0x3F) : Color.FromRgb(0xE2, 0xE5, 0xDD));
        Resources["Acento"] = acento;
        Resources["AcentoTexto"] = acentoTexto;
        Resources["SobreAcento"] = new SolidColorBrush(Tinta);
        Resources["MenuFondo"] = menu;
        Resources["MenuLinea"] = new SolidColorBrush(oscuro ? Color.FromRgb(0x3A, 0x40, 0x47) : Color.FromRgb(0xBF, 0xC5, 0xBA));
        Resources["PrimarioFondo"] = new SolidColorBrush(oscuro ? Dorado : Tinta);
        Resources["PrimarioTexto"] = new SolidColorBrush(oscuro ? Tinta : Color.FromRgb(0xFA, 0xF8, 0xF2));
        Resources["PrimarioHover"] = new SolidColorBrush(oscuro ? Color.FromRgb(0xFF, 0xD9, 0x6B) : Color.FromRgb(0x43, 0x38, 0x2C));
        Resources["PrimarioPresion"] = new SolidColorBrush(oscuro ? Color.FromRgb(0xEB, 0xB4, 0x24) : Color.FromRgb(0x1F, 0x1A, 0x14));
        Resources["FocoPrimario"] = new SolidColorBrush(oscuro ? Tinta : Dorado);
        string actual = _config.tema == "auto" ? "automático (" + _config.TemaEfectivo + ")" : _config.tema;
        BTema.Header = "Cambiar tema (" + actual + ")";
        MVTema.Header = "Cambiar tema";
        MVTemaAuto.IsChecked = _config.tema == "auto";
        MVTemaClaro.IsChecked = _config.tema == "claro";
        MVTemaOscuro.IsChecked = _config.tema == "oscuro";
        MFijar.Header = _fijado ? "Desfijar vista" : "Fijar vista";
        MNAtras.IsEnabled = _controlador.PuedeAtras;
        MNDelante.IsEnabled = _controlador.PuedeAdelante;
    }

    private void MenuFondoRecurso(System.Windows.Media.Brush fondo, System.Windows.Media.Brush linea)
    {
        try
        {
            Resources["MenuFondo"] = fondo;
            Resources["MenuLinea"] = linea;
        }
        catch { }
    }

    /// <summary>Muestra un archivo (ruta ya validada por el controlador).</summary>
    public void MostrarArchivo(string ruta, ModoVista modo, string icono, string rutaOriginal, int indice, int total, bool navegable)
    {
        if (_cerrando || _cerrada) return;
        EnviarVisor("stop"); // ningún medio queda sonando al cambiar de archivo o de modo
        _modo = modo;
        _rutaActual = ruta;
        _indiceMostrado = indice;
        _totalMostrado = total;
        _navegableMostrado = navegable;
        _cargaId++;
        _escala = 1.0;
        _giroImagen = 0;
        _reflejoHorizontal = _reflejoVertical = false;
        _vistaAlterna = false;
        _dividiendo = false;
        _enSkinMinecraft = false;
        _imagenOriginal = false;
        _skinMinecraftPosible = EsPngCompatibleMinecraft(ruta, modo);
        ActualizarControlesVista();
        ActualizarMenuImagen();

        AplicarTema();
        Img.Source = null;
        Img.LayoutTransform = null;
        Cargando.Visibility = Visibility.Hidden;
        TPos.Text = navegable && total > 1 ? $"{indice + 1} de {total}" : "";

        TNombre.Text = NombreVisible(ruta);
        string tipo = TipoBonito(ruta, modo);
        bool esCarpeta = Directory.Exists(ruta);
        var fi = new FileInfo(ruta);
        string tam;
        DateTime modificado;
        if (esCarpeta)
        {
            var di = new DirectoryInfo(ruta);
            tam = "Carpeta";
            modificado = di.Exists ? di.LastWriteTime : DateTime.Now;
        }
        else
        {
            tam = TamañoHumano(fi.Exists ? fi.Length : 0);
            modificado = fi.Exists ? fi.LastWriteTime : DateTime.Now;
        }
        string nivel = PreviewRouter.NivelTexto(PreviewRouter.Analizar(ruta).Nivel);
        _metaBase = $"{tipo}  |  {tam}  |  {modificado:yyyy-MM-dd HH:mm}  |  {nivel}";
        ActualizarMeta();

        _ajusteAspectoPermitido = true;
        AjustarTamaño(modo, fi);
        if (SystemParameters.ClientAreaAnimation)
            Marco.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0.72, 1, TimeSpan.FromMilliseconds(150)));

        if (modo == ModoVista.ImagenNativa)
        {
            Web.Visibility = Visibility.Collapsed;
            Img.Visibility = Visibility.Collapsed;
            Cargando.Visibility = Visibility.Visible;
            // La ventana solo se presenta cuando la imagen ya tiene píxeles.
            CargarImagen(ruta, _cargaId);
            return;
        }
        else
        {
            Img.Visibility = Visibility.Collapsed;
            // No mostrar una superficie vieja/negra: primero carga, luego aparece.
            Web.Visibility = Visibility.Collapsed;
            Cargando.Visibility = Visibility.Visible;
            if (_navegado && Web.CoreWebView2 != null)
            {
                // página ya cargada: el estado nuevo va por MENSAJE (sin recargar los
                // visores de Office) y el visor avisa con 'listo' cuando terminó
                Cargando.Visibility = Visibility.Visible;
                _ = EnviarEstadoAsync(_cargaId);
            }
            else
            {
                Cargando.Text = "Cargando vista...";
                Cargando.Visibility = Visibility.Visible;
                _versionNavegacion++;
                Web.CoreWebView2?.Navigate(ServidorAssets.Origen + $"/viewer.html?p={_versionNavegacion}");
            }
        }

        // La pre-inicialización usa ShowActivated=false; la vista real se presenta
        // al frente aunque la aplicación estuviera en la bandeja.
        PresentarAlFrente();
        _vistaRealMostrada = true;
    }

    /// <summary>Cierra y libera la vista; la próxima apertura crea otra limpia. Idempotente.</summary>
    public void Dormir()
    {
        ServidorAssets.Registrar("DORMIR entra cerrando=" + _cerrando + " cerrada=" + _cerrada);
        if (_cerrando || _cerrada) return;
        _cerrando = true;
        _cargaId++; // una carga tardía no puede reaparecer después de cerrar
        _vistaRealMostrada = false;
        // Si estaba en pantalla completa, la ventana se destruye: no se toca su
        // WindowState/Visibility mientras WPF pueda estar cerrándola.
        _pantallaCompleta = false;
        if (_info != null)
        {
            var info = _info;
            _info = null;
            try { info.Close(); } catch { }
        }
        EnviarVisor("stop");
        _relojMeta.Stop();
        // El cierre real se programa en el dispatcher: si venimos de Deactivated
        // (WmActivate) no se llama a Close() de forma reentrante dentro del cierre.
        try
        {
            Dispatcher.BeginInvoke(new Action(CerrarSiSigueViva), DispatcherPriority.Normal);
        }
        catch (Exception ex)
        {
            ServidorAssets.Registrar("DORMIR EXCEPCION: " + ex.Message);
        }
    }

    private void CerrarSiSigueViva()
    {
        if (_cerrada) return;
        ServidorAssets.Registrar("CERRAR-SI-VIVA");
        try { Close(); }
        catch (InvalidOperationException) { /* WPF ya inició el cierre de esta ventana */ }
        catch (Exception ex) { ServidorAssets.Registrar("DORMIR Close EXCEPCION: " + ex.Message); }
    }

    /// <summary>Estado nuevo al visor ya cargado (sin re-navegar): Office instantáneo.</summary>
    private async System.Threading.Tasks.Task EnviarEstadoAsync(int id)
    {
        try
        {
            string json = await _servidor.EsperarJsonAsync();
            if (id != _cargaId || !_navegado) return;
            using var validacion = System.Text.Json.JsonDocument.Parse(json);
            var nucleo = Web.CoreWebView2;
            try
            {
                using var estadoDoc = System.Text.Json.JsonDocument.Parse(json);
                string nombreEstado = estadoDoc.RootElement.TryGetProperty("nombre", out var n) ? n.GetString() ?? "" : "";
                string modoEstado = estadoDoc.RootElement.TryGetProperty("modo", out var m) ? m.GetString() ?? "" : "";
                ServidorAssets.Registrar("ESTADO archivo=" + nombreEstado + " modo=" + modoEstado + " id=" + id);
            }
            catch { }
            ServidorAssets.Registrar("ESTADO-MSG envio len=" + (json?.Length ?? 0) + " navegado=" + _navegado);
            if (nucleo != null && !string.IsNullOrEmpty(json))
                nucleo.PostWebMessageAsJson("{\"cmd\":\"estado\",\"estado\":" + json + "}");
        }
        catch (Exception ex)
        {
            ServidorAssets.Registrar("ESTADO-MSG EXCEPCION: " + ex.Message);
            Cargando.Text = "No se pudo preparar la vista. Vuelve a abrir el archivo.";
            Cargando.Visibility = Visibility.Visible;
        }
    }

    // ---------- imagen nativa (camino rápido) ----------

    private async void CargarImagen(string ruta, int id)
    {
        try
        {
            var fuente = await System.Threading.Tasks.Task.Run(() =>
            {
                var fi = new FileInfo(ruta);
                var bi = new BitmapImage();
                bi.BeginInit();
                bi.CacheOption = BitmapCacheOption.OnLoad;
                bi.UriSource = new Uri(ruta);
                if (fi.Length > 3_500_000) bi.DecodePixelWidth = 2600;
                bi.EndInit();
                bi.Freeze();

                ImageSource final = bi;
                int ori = LeerOrientacion(bi);
                if (ori >= 2 && ori <= 8)
                {
                    var tb = new TransformedBitmap { Source = bi };
                    switch (ori)
                    {
                        case 2: tb.Transform = Congelar(new ScaleTransform(-1, 1)); break;
                        case 3: tb.Transform = Congelar(new RotateTransform(180)); break;
                        case 4: tb.Transform = Congelar(new ScaleTransform(1, -1)); break;
                        case 5: tb.Transform = Congelar(Grupo(new RotateTransform(90), new ScaleTransform(-1, 1))); break;
                        case 6: tb.Transform = Congelar(new RotateTransform(90)); break;
                        case 7: tb.Transform = Congelar(Grupo(new RotateTransform(270), new ScaleTransform(-1, 1))); break;
                        case 8: tb.Transform = Congelar(new RotateTransform(270)); break;
                    }
                    final = tb;
                }
                return final;
            });

            if (id != _cargaId || _cerrando || _cerrada) return; // llegó otro archivo o se cerró la vista
            Img.Source = fuente;
            Img.Visibility = Visibility.Visible;
            Cargando.Visibility = Visibility.Hidden;
            ServidorAssets.Registrar("IMAGEN ok id=" + id + " " + fuente.Width + "x" + fuente.Height);

            // tamaño natural de la imagen para ajustar la ventana
            if (fuente is BitmapSource bs && bs.PixelWidth > 0)
            {
                _metaBase += "  |  " + bs.PixelWidth + " × " + bs.PixelHeight + " px";
                ActualizarMeta();
                AjustarPorAspecto(bs.PixelWidth, bs.PixelHeight);
            }
            PresentarAlFrente();
            _vistaRealMostrada = true;
        }
        catch (Exception ex)
        {
            if (id == _cargaId && !_cerrando && !_cerrada)
            {
                ServidorAssets.Registrar("IMAGEN error id=" + id + " " + ex.Message);
                Img.Visibility = Visibility.Collapsed;
                Cargando.Text = "No se pudo mostrar la imagen. Enter abre con su aplicación.";
                Cargando.Visibility = Visibility.Visible;
                TMeta.Text = "No se pudo mostrar la imagen  |  Enter para abrir con su app";
                PresentarAlFrente();
                _vistaRealMostrada = true;
            }
        }
    }

    private static TransformGroup Grupo(params Transform[] transforms)
    {
        var g = new TransformGroup();
        foreach (var t in transforms) g.Children.Add(t);
        return g;
    }

    private static T Congelar<T>(T f) where T : System.Windows.Freezable
    {
        if (f.CanFreeze) f.Freeze();
        return f;
    }

    private static int LeerOrientacion(BitmapImage bi)
    {
        try
        {
            var frame = BitmapFrame.Create(bi);
            if (frame.Metadata is BitmapMetadata meta &&
                meta.ContainsQuery("/app1/ifd/exif/{ushort=274}"))
            {
                object? v = meta.GetQuery("/app1/ifd/exif/{ushort=274}");
                if (v is ushort u) return u;
                if (v is int i) return i;
            }
        }
        catch { }
        return 1;
    }

    // ---------- tamaño de ventana ----------

    private void AjustarTamaño(ModoVista modo, FileInfo fi)
    {
        var wa = SystemParameters.WorkArea;
        double pw = wa.Width * 0.86, ph = wa.Height * 0.86;
        (double w, double h) = modo switch
        {
            ModoVista.Pdf => (Math.Min(1000, pw), Math.Min(740, ph)),
            ModoVista.Html or ModoVista.Texto or ModoVista.Markdown => (Math.Min(1100, pw), Math.Min(720, ph)),
            ModoVista.Docx or ModoVista.Hoja => (Math.Min(1020, pw), Math.Min(700, ph)),
            ModoVista.Presentacion => (Math.Min(1040, pw), Math.Min(710, ph)),
            ModoVista.Modelo3d => (Math.Min(880, pw), Math.Min(650, ph)),
            ModoVista.Carpeta => (Math.Min(1000, pw), Math.Min(660, ph)),
            ModoVista.Zip => (Math.Min(920, pw), Math.Min(640, ph)),
            ModoVista.Fuente => (Math.Min(780, pw), Math.Min(540, ph)),
            ModoVista.Media => (Math.Min(960, pw), Math.Min(640, ph)),
            ModoVista.Tarjeta => (Math.Min(580, pw), Math.Min(360, ph)),
            _ => (Math.Min(960, pw), Math.Min(640, ph))
        };
        _ajustandoVentana = true;
        try { Width = w; Height = h; Centrar(); }
        finally { _ajustandoVentana = false; }
    }

    private void AjustarPorAspecto(int px, int py)
    {
        if (!_ajusteAspectoPermitido) return;
        var wa = SystemParameters.WorkArea;
        double maxW = wa.Width * 0.86, maxH = wa.Height * 0.86;
        double k = Math.Min(maxW / px, maxH / py);
        // límites: no enana ni gigante
        k = Math.Clamp(k, 0.12, 1.6);
        _ajustandoVentana = true;
        try
        {
            Width = Math.Max(420, Math.Min(px * k + 44, maxW));
            Height = Math.Max(320, Math.Min(py * k + 100, maxH));
            Centrar();
        }
        finally { _ajustandoVentana = false; }
    }

    private void Centrar()
    {
        var wa = SystemParameters.WorkArea;
        Left = wa.Left + (wa.Width - Width) / 2;
        Top = wa.Top + (wa.Height - Height) / 2;
    }

    // ---------- teclas y ratón ----------

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (_cerrando || _cerrada) return;
        // F11 funciona siempre que la ventana tenga el foco, aunque el visor tenga un control activo.
        if (e.Key == Key.F11 && Keyboard.Modifiers == ModifierKeys.None)
        {
            e.Handled = true;
            AlternarPantallaCompleta();
            return;
        }
        if (EntradaTeclado.InteractivoEnVisor) return;
        // Alt+← / Alt+→: historial real de vistas (no confundir con ←/→ de archivo).
        if ((Keyboard.Modifiers & ModifierKeys.Alt) == ModifierKeys.Alt)
        {
            var teclaAlt = e.Key == Key.System ? e.SystemKey : e.Key;
            if (teclaAlt == Key.Left) { e.Handled = true; _controlador.Atras(); return; }
            if (teclaAlt == Key.Right) { e.Handled = true; _controlador.Adelante(); return; }
        }
        if ((Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            switch (e.Key)
            {
                case Key.F: e.Handled = true; AlternarFijado(); return;
                case Key.I: e.Handled = true; AbrirInformacion(); return;
                case Key.E: e.Handled = true; AbrirEditor(); return;
                case Key.OemPlus:
                case Key.Add: e.Handled = true; CambiarZoom(1.15); return;
                case Key.OemMinus:
                case Key.Subtract: e.Handled = true; CambiarZoom(1 / 1.15); return;
                case Key.D0:
                case Key.NumPad0: e.Handled = true; RestablecerZoom(); return;
            }
        }
        // Reproductor multimedia: si el foco sigue en la ventana (no en WebView2),
        // sus teclas propias se reenvían al reproductor en vez de cambiar de archivo.
        if (_modo == ModoVista.Media && Keyboard.Modifiers == ModifierKeys.None)
        {
            string? teclaMedia = e.Key switch
            {
                Key.Left => "ArrowLeft", Key.Right => "ArrowRight",
                Key.Up => "ArrowUp", Key.Down => "ArrowDown",
                Key.J => "j", Key.L => "l", Key.K => "k", Key.M => "m",
                Key.F => "f", Key.P => "p", Key.Home => "Home", Key.End => "End",
                Key.D0 => "0", Key.D1 => "1", Key.D2 => "2", Key.D3 => "3", Key.D4 => "4",
                Key.D5 => "5", Key.D6 => "6", Key.D7 => "7", Key.D8 => "8", Key.D9 => "9",
                _ => null
            };
            if (teclaMedia != null)
            {
                e.Handled = true;
                EnviarTeclaReproductor(teclaMedia);
                return;
            }
        }
        switch (e.Key)
        {
            case Key.Space:
                e.Handled = true;
                if (_modo == ModoVista.Media) EnviarVisor("toggle");
                else if (!_fijado) _controlador.Cerrar(true);
                else AvisarQueEstaFijada();
                break;
            case Key.Escape:
                e.Handled = true;
                if (_pantallaCompleta) SalirPantallaCompleta();
                else if (!_fijado) _controlador.Cerrar(true);
                else AvisarQueEstaFijada();
                break;
            case Key.Left:
                e.Handled = true;
                _controlador.Navegar(-1);
                break;
            case Key.Right:
                e.Handled = true;
                _controlador.Navegar(1);
                break;
            case Key.Enter:
                e.Handled = true;
                // QuickLook: Enter abre el archivo con su app y cierra la vista
                _controlador.AbrirConApp();
                if (!_fijado) _controlador.Cerrar();
                break;
        }
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        // Rueda normal = desplazamiento del visor. Zoom solo con Ctrl+rueda.
        if ((Keyboard.Modifiers & ModifierKeys.Control) != ModifierKeys.Control) return;
        double paso = e.Delta > 0 ? 1.15 : 1 / 1.15;
        CambiarZoom(paso);
        e.Handled = true;
    }

    private void CambiarZoom(double factor)
    {
        if (_modo == ModoVista.ImagenNativa && Img.Source != null)
        {
            _escala = Math.Clamp(_escala * factor, 0.2, 8);
            AplicarTransformacionImagen();
        }
        else if (Web.Visibility == Visibility.Visible && Web.CoreWebView2 != null)
        {
            try { Web.ZoomFactor = Math.Clamp(Web.ZoomFactor * factor, 0.25, 5); } catch { }
        }
    }

    private void RestablecerZoom()
    {
        if (Web.Visibility == Visibility.Visible && Web.CoreWebView2 != null)
        {
            try { Web.ZoomFactor = 1.0; } catch { }
        }
        else if (_modo == ModoVista.ImagenNativa && Img.Source != null)
        {
            _escala = 1.0;
            AplicarTransformacionImagen();
        }
    }

    private void EnviarVisor(string cmd)
    {
        try { Web.CoreWebView2?.PostWebMessageAsJson("{\"cmd\":\"" + cmd + "\"}"); } catch { }
    }

    private void EnviarTeclaReproductor(string tecla)
    {
        try { Web.CoreWebView2?.PostWebMessageAsJson("{\"cmd\":\"media-tecla\",\"tecla\":\"" + tecla + "\"}"); } catch { }
    }

    // El gancho global recibe estas teclas aunque Word/PDF/WebView2 tenga el foco.
    public void TeclaDesdeGancho(uint vk)
    {
        if (_cerrando || _cerrada) return;
        if (EntradaTeclado.TextoEnVisor || EntradaTeclado.InteractivoEnVisor) return;
        if (vk == 0x20)
        {
            if (_fijado) AvisarQueEstaFijada();
            else if (_modo == ModoVista.Media) EnviarVisor("toggle");
            else _controlador.Cerrar(true);
        }
        else if (vk == 0x1B)
        {
            if (_pantallaCompleta) SalirPantallaCompleta();
            else if (_fijado) AvisarQueEstaFijada();
            else _controlador.Cerrar(true);
        }
    }

    private void Barra_Arrastrar(object sender, MouseButtonEventArgs e)
    {
        try { DragMove(); } catch { }
    }

    private static bool EsPngCompatibleMinecraft(string ruta, ModoVista modo)
    {
        if (modo != ModoVista.ImagenNativa || !string.Equals(Path.GetExtension(ruta), ".png", StringComparison.OrdinalIgnoreCase)) return false;
        try
        {
            var frame = BitmapFrame.Create(new Uri(ruta), BitmapCreateOptions.DelayCreation, BitmapCacheOption.OnLoad);
            int w = frame.PixelWidth, h = frame.PixelHeight;
            return w >= 64 && w % 64 == 0 && (h == w || h == w / 2);
        }
        catch { return false; }
    }

    /// <summary>Sincroniza las entradas de los menús (superior, barra inferior y contextuales) con el modo actual.</summary>
    private void ActualizarControlesVista()
    {
        bool esHtml = _modo == ModoVista.Html && !_enSkinMinecraft;
        bool esMd = _modo == ModoVista.Markdown && !_enSkinMinecraft;
        bool esImagen = _modo == ModoVista.ImagenNativa && !_enSkinMinecraft;
        bool skin = _skinMinecraftPosible && (esImagen || _enSkinMinecraft);

        Visibility visImagen = esImagen ? Visibility.Visible : Visibility.Collapsed;
        BImagen.Visibility = visImagen;
        BMImagen.Visibility = visImagen;
        TabsImagen.Visibility = visImagen;
        BTabVista.FontWeight = !_imagenOriginal ? FontWeights.SemiBold : FontWeights.Normal;
        BTabOriginal.FontWeight = _imagenOriginal ? FontWeights.SemiBold : FontWeights.Normal;
        BMImagen.IsEnabled = !_imagenOriginal;
        BImagen.IsEnabled = !_imagenOriginal;

        Visibility visCodigo = (esHtml || esMd) ? Visibility.Visible : Visibility.Collapsed;
        Visibility visDividir = esHtml ? Visibility.Visible : Visibility.Collapsed;
        BCodigo.Visibility = visCodigo;
        BDividir.Visibility = visDividir;
        MVCodigo.Visibility = visCodigo;
        MVDividir.Visibility = visDividir;

        string etiquetaCodigo = _vistaAlterna
            ? (esHtml ? "Volver a página" : "Volver a Markdown")
            : (esHtml ? "Ver código" : "Ver Markdown");
        string etiquetaDividir = _dividiendo ? "Unir página y código" : "Dividir página y código";
        BCodigo.Header = _vistaAlterna ? (esHtml ? "Página" : "Markdown") : "Código";
        BDividir.Header = _dividiendo ? "Unir" : "Dividir";
        MVCodigo.Header = etiquetaCodigo;
        MVDividir.Header = etiquetaDividir;

        Visibility visSkin = skin ? Visibility.Visible : Visibility.Collapsed;
        string etiquetaSkin = _enSkinMinecraft ? "Volver a imagen" : "Ver como skin de Minecraft";
        BMinecraft.Visibility = visSkin;
        BMinecraft.Header = etiquetaSkin;
        MMinecraft.Visibility = visSkin;
        MMinecraft.Header = etiquetaSkin;
        SepImagenMinecraft.Visibility = visSkin;

        bool hayCodigo = visCodigo == Visibility.Visible || visDividir == Visibility.Visible;
        SepVerCodigo.Visibility = hayCodigo ? Visibility.Visible : Visibility.Collapsed;
        SepVistaInferior.Visibility = (hayCodigo || visSkin == Visibility.Visible) ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Minecraft_Click(object sender, RoutedEventArgs e)
    {
        if (_cerrando || _cerrada || _rutaActual == "" || !File.Exists(_rutaActual) || !_skinMinecraftPosible) return;
        if (_enSkinMinecraft)
        {
            // Volver a la imagen nativa original (el PNG no se toca).
            EnviarVisor("stop");
            _enSkinMinecraft = false;
            _modo = ModoVista.ImagenNativa;
            _vistaAlterna = false;
            _dividiendo = false;
            _cargaId++;
            _escala = 1.0;
            _giroImagen = 0;
            _reflejoHorizontal = _reflejoVertical = false;
            ActualizarControlesVista();
            ActualizarMenuImagen();
            Web.Visibility = Visibility.Collapsed;
            Img.Visibility = Visibility.Collapsed;
            Img.Source = null;
            Img.LayoutTransform = null;
            Cargando.Text = "Cargando vista...";
            Cargando.Visibility = Visibility.Visible;
            CargarImagen(_rutaActual, _cargaId);
            return;
        }
        string json = "{\"modo\":\"skin\",\"nombre\":" + JsonEncoderEscape.Escape(Path.GetFileName(_rutaActual)) +
            ",\"ext\":\"png\",\"src\":\"/file/png\",\"tema\":\"" + _config.TemaEfectivo + "\",\"autogiro\":" + (_config.autogiro ? "true" : "false") + "}";
        _enSkinMinecraft = true;
        _modo = ModoVista.ImagenWeb;
        _vistaAlterna = false;
        _dividiendo = false;
        ActualizarControlesVista();
        ActualizarMenuImagen();
        Img.Visibility = Visibility.Collapsed;
        Web.Visibility = Visibility.Collapsed;
        Cargando.Text = "Cargando vista...";
        Cargando.Visibility = Visibility.Visible;
        _servidor.EstablecerEstadoDirecto(json);
        if (_navegado) EnviarEstadoAhora();
        else Web.CoreWebView2?.Navigate(ServidorAssets.Origen + "/viewer.html?p=" + (++_versionNavegacion));
    }

    public void AlternarFijado() => EstablecerFijado(!_fijado);

    public void EstablecerFijado(bool valor)
    {
        if (_cerrando || _cerrada) return;
        _fijado = valor;
        Topmost = _fijado;
        BFijar.Content = _fijado ? "Desfijar" : "Fijar";
        if (_info != null) _info.Topmost = _fijado;
        ServidorAssets.Registrar("FIJAR " + (_fijado ? "activado" : "desactivado") + " topmost=" + Topmost);
        ActualizarMeta();
        PresentarAlFrente();
    }

    private void Fijar_Click(object sender, RoutedEventArgs e) => AlternarFijado();

    private async void AbrirInformacion()
    {
        if (_cerrando || _cerrada || _rutaActual == "") return;
        if (_info != null)
        {
            var abierta = _info;
            _info = null;
            try { abierta.Close(); } catch { }
            return;
        }
        var ventana = new VentanaInfo(_rutaActual, _config.TemaEfectivo == "oscuro", _fijado);
        _info = ventana;
        ventana.Closed += (_, _) => { if (ReferenceEquals(_info, ventana)) _info = null; };
        try { ventana.Show(); }
        catch (Exception ex)
        {
            ServidorAssets.Registrar("INFO ventana: " + ex.Message);
            _info = null;
            return;
        }
        try
        {
            var datos = await InformacionArchivo.ObtenerAsync(_rutaActual, _modo);
            if (ReferenceEquals(_info, ventana) && !_cerrando && !_cerrada)
                ventana.Actualizar(datos.Select(d => new CampoInfo(d.Clave, d.Valor)));
        }
        catch (Exception ex)
        {
            if (ReferenceEquals(_info, ventana) && !_cerrando && !_cerrada)
                ventana.Actualizar(new[] { new CampoInfo("Error", ex.Message) });
        }
    }

    private void Info_Click(object sender, RoutedEventArgs e) => AbrirInformacion();

    private void AbrirEditor()
    {
        if (_cerrando || _cerrada || _rutaActual == "") return;
        try
        {
            Process.Start(new ProcessStartInfo("code", "\"" + _rutaActual + "\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ServidorAssets.Registrar("EDITOR " + ex.Message);
            _controlador.AbrirConApp();
        }
    }

    private void MenuVista_Click(object sender, RoutedEventArgs e)
    {
        if (BVista.ContextMenu is { } menu)
        {
            menu.PlacementTarget = BVista;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Top;
            menu.HorizontalOffset = 0;
            menu.VerticalOffset = -4;
            menu.IsOpen = true;
        }
    }

    private void MenuImagen_Click(object sender, RoutedEventArgs e)
    {
        if (BImagen.ContextMenu is { } menu)
        {
            menu.PlacementTarget = BImagen;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Top;
            menu.HorizontalOffset = 0;
            menu.VerticalOffset = -4;
            menu.IsOpen = true;
        }
    }

    // --- Barra de menús superior: abre el ContextMenu del botón ---
    private void AbrirMenu_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.ContextMenu != null)
        {
            btn.ContextMenu.PlacementTarget = btn;
            btn.ContextMenu.IsOpen = true;
        }
    }

    // --- Archivo ---
    private void AbrirEditor_Click(object sender, RoutedEventArgs e) => AbrirEditor();

    private void AbrirCarpeta_Click(object sender, RoutedEventArgs e)
    {
        if (_rutaActual == "") return;
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + _rutaActual + "\"") { UseShellExecute = true });
        }
        catch { }
    }

    // --- Navegar ---
    private void Subir_Click(object sender, RoutedEventArgs e) => _controlador.Subir();

    private void Anterior_Click(object sender, RoutedEventArgs e) => _controlador.Navegar(-1);

    private void Siguiente_Click(object sender, RoutedEventArgs e) => _controlador.Navegar(1);

    private void Atajos_Click(object sender, RoutedEventArgs e)
    {
        System.Windows.MessageBox.Show(
            "Cerrar vista: Esc o Espacio (fuera de un control)\n" +
            "Historial: Alt+← / Alt+→  ·  Botones laterales del ratón\n" +
            "Archivos: ← / →  ·  Abrir con su app: Enter\n" +
            "Zoom: Ctrl+rueda · Ctrl++ / Ctrl+- / Ctrl+0\n" +
            "Pantalla completa: F11\n" +
            "Fijar vista: Ctrl+F  ·  Información: Ctrl+I  ·  Editor: Ctrl+E",
            "Atajos de teclado · Vistia", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    // --- Ver / Tema ---
    private void Tema_Click(object sender, RoutedEventArgs e) => _controlador.AlternarTema();

    private void TemaAuto_Click(object sender, RoutedEventArgs e) => _controlador.EstablecerTema("auto");

    private void TemaClaro_Click(object sender, RoutedEventArgs e) => _controlador.EstablecerTema("claro");

    private void TemaOscuro_Click(object sender, RoutedEventArgs e) => _controlador.EstablecerTema("oscuro");

    private void ZoomMas_Click(object sender, RoutedEventArgs e)
    {
        if (Web.Visibility == Visibility.Visible && Web.CoreWebView2 != null)
        {
            try { Web.ZoomFactor = Math.Clamp(Web.ZoomFactor * 1.15, 0.25, 5); } catch { }
        }
        else if (_modo == ModoVista.ImagenNativa && Img.Source != null)
        {
            _escala = Math.Clamp(_escala * 1.15, 0.2, 8);
            AplicarTransformacionImagen();
        }
    }

    private void ZoomMenos_Click(object sender, RoutedEventArgs e)
    {
        if (Web.Visibility == Visibility.Visible && Web.CoreWebView2 != null)
        {
            try { Web.ZoomFactor = Math.Clamp(Web.ZoomFactor / 1.15, 0.25, 5); } catch { }
        }
        else if (_modo == ModoVista.ImagenNativa && Img.Source != null)
        {
            _escala = Math.Clamp(_escala / 1.15, 0.2, 8);
            AplicarTransformacionImagen();
        }
    }

    private void ZoomReset_Click(object sender, RoutedEventArgs e)
    {
        if (Web.Visibility == Visibility.Visible && Web.CoreWebView2 != null)
        {
            try { Web.ZoomFactor = 1.0; } catch { }
        }
        else if (_modo == ModoVista.ImagenNativa && Img.Source != null)
        {
            _escala = 1.0;
            AplicarTransformacionImagen();
        }
    }

    // --- Ayuda ---
    private void AcercaDe_Click(object sender, RoutedEventArgs e)
    {
        var v = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
        string ver = v == null ? "1.3.0" : $"{v.Major}.{v.Minor}.{v.Build}";
        System.Windows.MessageBox.Show($"Vistia {ver}\nVista previa universal local\nPowered by Cami-OS · @cami4844", "Acerca de Vistia", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void VerRegistro_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string ruta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Vistia", "registro.log");
            if (File.Exists(ruta)) Process.Start(new ProcessStartInfo(ruta) { UseShellExecute = true });
            else System.Windows.MessageBox.Show("El registro todavía no tiene entradas", "Vistia", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch { }
    }

    private void AbrirCarpetaConfig_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string carpeta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Vistia");
            if (Directory.Exists(carpeta)) Process.Start(new ProcessStartInfo(carpeta) { UseShellExecute = true });
        }
        catch { }
    }
    private void PantallaCompleta_Click(object sender, RoutedEventArgs e) => AlternarPantallaCompleta();
    private void RotarIzquierda_Click(object sender, RoutedEventArgs e) => RotarImagen(-90);
    private void RotarDerecha_Click(object sender, RoutedEventArgs e) => RotarImagen(90);

    private void RotarImagen(int grados)
    {
        _giroImagen = (_giroImagen + grados + 360) % 360;
        AplicarTransformacionImagen();
    }

    private void ReflejarHorizontal_Click(object sender, RoutedEventArgs e)
    {
        _reflejoHorizontal = !_reflejoHorizontal;
        AplicarTransformacionImagen();
    }

    private void ReflejarVertical_Click(object sender, RoutedEventArgs e)
    {
        _reflejoVertical = !_reflejoVertical;
        AplicarTransformacionImagen();
    }

    private void RestablecerImagen_Click(object sender, RoutedEventArgs e)
    {
        _giroImagen = 0;
        _reflejoHorizontal = _reflejoVertical = false;
        _escala = 1;
        AplicarTransformacionImagen();
    }

    private void TabImagenVista_Click(object sender, RoutedEventArgs e)
    {
        if (_modo != ModoVista.ImagenNativa || _enSkinMinecraft) return;
        _imagenOriginal = false;
        ActualizarControlesVista();
        AplicarTransformacionImagen();
        ActualizarMeta();
    }

    private void TabImagenOriginal_Click(object sender, RoutedEventArgs e)
    {
        if (_modo != ModoVista.ImagenNativa || _enSkinMinecraft) return;
        _imagenOriginal = true;
        Img.LayoutTransform = null;
        ActualizarControlesVista();
        ActualizarMeta();
    }

    private BitmapSource? ImagenParaExportar()
    {
        if (Img.Source is not BitmapSource fuente || fuente.PixelWidth <= 0 || fuente.PixelHeight <= 0) return null;
        int w = fuente.PixelWidth, h = fuente.PixelHeight;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            var transform = new TransformGroup();
            transform.Children.Add(new TranslateTransform(w / 2.0, h / 2.0));
            if (Img.LayoutTransform is TransformGroup actual)
                foreach (var t in actual.Children) transform.Children.Add(t);
            transform.Children.Add(new TranslateTransform(-w / 2.0, -h / 2.0));
            dc.PushTransform(transform);
            dc.DrawImage(fuente, new Rect(0, 0, w, h));
        }
        var mapa = new RenderTargetBitmap(w, h, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        mapa.Render(visual);
        mapa.Freeze();
        return mapa;
    }

    private void CopiarImagen_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var imagen = ImagenParaExportar();
            if (imagen == null) return;
            System.Windows.Clipboard.SetImage(imagen);
            ServidorAssets.Registrar("IMAGEN copiada al portapapeles");
        }
        catch (Exception ex) { ServidorAssets.Registrar("IMAGEN copiar: " + ex.Message); }
    }

    private void GuardarImagenPng_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var imagen = ImagenParaExportar();
            if (imagen == null) return;
            var dialogo = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Guardar imagen como PNG",
                Filter = "PNG (*.png)|*.png",
                FileName = Path.GetFileNameWithoutExtension(_rutaActual) + ".png"
            };
            if (dialogo.ShowDialog(this) != true) return;
            var cod = new PngBitmapEncoder();
            cod.Frames.Add(BitmapFrame.Create(imagen));
            using var flujo = File.Create(dialogo.FileName);
            cod.Save(flujo);
            ServidorAssets.Registrar("IMAGEN guardada PNG " + dialogo.FileName);
        }
        catch (Exception ex) { ServidorAssets.Registrar("IMAGEN guardar PNG: " + ex.Message); }
    }

    private void AplicarTransformacionImagen()
    {
        if (_modo != ModoVista.ImagenNativa) return;
        if (_imagenOriginal) { Img.LayoutTransform = null; return; }
        var grupo = new TransformGroup();
        grupo.Children.Add(new ScaleTransform(_escala * (_reflejoHorizontal ? -1 : 1), _escala * (_reflejoVertical ? -1 : 1)));
        grupo.Children.Add(new RotateTransform(_giroImagen));
        Img.LayoutTransform = grupo;
        ActualizarMenuImagen();
    }

    private void ActualizarMenuImagen()
    {
        MIReflejoH.IsChecked = _reflejoHorizontal;
        MIReflejoV.IsChecked = _reflejoVertical;
        MReflejoH.IsChecked = _reflejoHorizontal;
        MReflejoV.IsChecked = _reflejoVertical;
        bool hayCambios = _giroImagen != 0 || _reflejoHorizontal || _reflejoVertical || Math.Abs(_escala - 1) > 0.001;
        MIRestablecer.IsEnabled = hayCambios;
        MRestablecerImagen.IsEnabled = hayCambios;
    }

    private void Codigo_Click(object sender, RoutedEventArgs e)
    {
        if (_enSkinMinecraft || _modo is not (ModoVista.Html or ModoVista.Markdown)) return;
        _vistaAlterna = !_vistaAlterna;
        _dividiendo = false;
        ActualizarControlesVista();
        EnviarVisor(_vistaAlterna ? "codigo" : "pagina");
    }

    private void Dividir_Click(object sender, RoutedEventArgs e)
    {
        if (_enSkinMinecraft || _modo != ModoVista.Html) return;
        _dividiendo = !_dividiendo;
        _vistaAlterna = false;
        ActualizarControlesVista();
        EnviarVisor(_dividiendo ? "dividir" : "pagina");
    }

    private void ActualizarMeta()
    {
        TMeta.Text = (_fijado ? "FIJADA · Desfija para cerrar  |  " : "") + _metaBase +
            (_imagenOriginal && _modo == ModoVista.ImagenNativa ? "  |  Original sin transformar" : "") +
            (_fijado ? "" : "  |  Espacio/Esc cierra · ←/→ archivo · Alt+←/→ historial");
    }

    public void AvisarQueEstaFijada()
    {
        TMeta.Text = "Vista fijada: pulsa Desfijar y después podrás cerrarla";
    }

    private void Abrir_Click(object sender, RoutedEventArgs e) => _controlador.AbrirConApp();
    private void Cerrar_Click(object sender, RoutedEventArgs e)
    {
        if (_fijado) AvisarQueEstaFijada();
        else _controlador.Cerrar(true);
    }

    // ---------- helpers ----------

    private void RefrescarMetaMedia() { /* reservado */ }

    private static string TamañoHumano(long b)
    {
        if (b < 1024) return $"{b} B";
        if (b < 1024 * 1024) return $"{b / 1024.0:0.#} KB";
        if (b < 1024L * 1024 * 1024) return $"{b / 1048576.0:0.#} MB";
        return $"{b / 1073741824.0:0.##} GB";
    }

    private static string NombreVisible(string ruta)
    {
        try
        {
            string limpia = ruta.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string nombre = Path.GetFileName(limpia);
            return string.IsNullOrEmpty(nombre) ? ruta : nombre;
        }
        catch { return ruta; }
    }

    private static string TipoBonito(string ruta, ModoVista modo)
    {
        string ext = Path.GetExtension(ruta).TrimStart('.').ToUpperInvariant();
        return modo switch
        {
            ModoVista.ImagenNativa or ModoVista.ImagenWeb or ModoVista.ImagenExtendida => $"Imagen {ext}",
            ModoVista.Media => PreviewRouter.EsAudio(Path.GetExtension(ruta)) ? $"Audio {ext}" : $"Video {ext}",
            ModoVista.Pdf => "Documento PDF",
            ModoVista.Html => "Página HTML",
            ModoVista.Texto => string.IsNullOrEmpty(ext) ? "Texto" : $"Texto {ext}",
            ModoVista.Markdown => "Markdown",
            ModoVista.Docx => "Word (docx)",
            ModoVista.Hoja => $"Hoja {ext}",
            ModoVista.Presentacion => "PowerPoint",
            ModoVista.Zip => $"Comprimido {ext}",
            ModoVista.Modelo3d => $"Modelo 3D {ext}",
            ModoVista.Fuente => $"Fuente {ext}",
            ModoVista.Carpeta => "Carpeta",
            _ => string.IsNullOrEmpty(ext) ? "Archivo" : $"Archivo {ext}"
        };
    }
}
