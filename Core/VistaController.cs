using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using MessageBox = System.Windows.MessageBox;

namespace Vistia.Core;

/// <summary>
/// Orquesta la vista: recibe el espacio, lee la selección, administra la lista
/// navegable de la carpeta y le pasa las órdenes a la ventana de vista.
/// </summary>
public sealed class VistaController
{
    private PreviewWindow? _ventana;
    private readonly Config _config;
    private readonly ServidorAssets _servidor;

    private List<string> _lista = new();
    private int _indice = -1;
    private int _secuenciaRuta;
    private int _secuenciaActivacion;
    private string _rutaActual = "";
    private IntPtr _hwndOrigen;
    private bool _navegable;
    private readonly Stack<string> _historialCarpetas = new();
    private bool _navegacionInterna;

    public VistaController(Config config, ServidorAssets servidor)
    {
        _config = config;
        _servidor = servidor;
    }

    public event Action? EstadoCambio;

    public bool Visible => _ventana?.VisibleReal == true;
    public bool FijadoActual => _ventana?.Fijado == true;

    public async void Precalentar()
    {
        try { await AsegurarVentana(); }
        catch (Exception ex) { ServidorAssets.Registrar("PRECALENTAR EXCEPCION: " + ex.Message); }
    }

    /// <summary>Espacio pulsado en una ventana candidata, sin congelar la UI al leer COM.</summary>
    public async System.Threading.Tasks.Task<bool> EspacioAsync(IntPtr hwndFg, string clase)
    {
        int secuencia = ++_secuenciaActivacion;
        // Cualquier pulsación nueva invalida una apertura que aún estaba esperando.
        ++_secuenciaRuta;
        try
        {
            ServidorAssets.Registrar("ESPACIO clase=" + clase + " visible=" + Visible + " secuencia=" + secuencia);
            if (!EntradaTeclado.EsAperturaArchivosValida(hwndFg)) return false;
            if (Visible)
            {
                Cerrar(true);
                return true;
            }

            Seleccion? sel;
            if (clase == "#32770")
            {
                sel = await System.Threading.Tasks.Task.Run(() => ShellSelection.LeerDeDialogo(hwndFg));
            }
            else if (clase is "Progman" or "WorkerW")
            {
                if (ShellSelection.BuscarDefView(hwndFg) == IntPtr.Zero) return false;
                sel = await System.Threading.Tasks.Task.Run(() => ShellSelection.Leer(hwndFg, true));
            }
            else
            {
                sel = await System.Threading.Tasks.Task.Run(() => ShellSelection.Leer(hwndFg, false));
            }

            // Una lectura lenta de una pulsación anterior no puede abrir después.
            if (secuencia != _secuenciaActivacion)
            {
                ServidorAssets.Registrar("ESPACIO descartado por secuencia " + secuencia);
                return true;
            }
            if (sel == null || sel.Rutas.Count == 0)
            {
                // Una carpeta activa sirve para componer rutas, NUNCA como sustituto
                // de una selección fallida. Una carpeta elegida sí llega en Rutas.
                ServidorAssets.Registrar("ESPACIO sin seleccion valida; no se abre la carpeta actual ni una ruta anterior");
                return false;
            }

            _hwndOrigen = sel.HwndVista;
            PrepararLista(sel);
            ServidorAssets.Registrar("ESPACIO fuente=" + sel.Fuente + " lista=" + _lista.Count + " indice=" + _indice);
            if (_lista.Count == 0 || _indice < 0) return false;
            _ = AbrirEn(_indice);
            return true;
        }
        catch (Exception ex)
        {
            ServidorAssets.Registrar("ESPACIO EXCEPCION: " + ex);
            return false;
        }
    }

    /// <summary>Modo QA/determinista: abre una ruta concreta.</summary>
    public async void AbrirRutaDirecta(string ruta)
    {
        try
        {
            ServidorAssets.Registrar("DIRECTA: entra " + ruta);
            _lista = new List<string> { ruta };
            _indice = 0;
            _navegable = false;
            _hwndOrigen = IntPtr.Zero;
            int solicitud = ++_secuenciaRuta;
            await AsegurarVentana();
            if (solicitud != _secuenciaRuta) return;
            ServidorAssets.Registrar("DIRECTA: ventana lista");
            await MostrarRuta(ruta, solicitud);
            ServidorAssets.Registrar("DIRECTA: mostrada");
        }
        catch (Exception ex)
        {
            ServidorAssets.Registrar("DIRECTA EXCEPCION: " + ex);
            MessageBox.Show("Vistia --preview: " + ex.Message, "Vistia");
        }
    }

    private void PrepararLista(Seleccion sel)
    {
        _navegable = true;
        if (sel.Rutas.Count > 1)
        {
            _lista = sel.Rutas.ToList();
            _indice = 0;
            return;
        }

        if (sel.Rutas.Count == 1)
        {
            string ruta = sel.Rutas[0];
            string carpeta = Directory.Exists(ruta)
                ? (Path.GetDirectoryName(ruta) ?? ruta)
                : (Path.GetDirectoryName(ruta) ?? sel.Carpeta);
            _rutaActual = ruta;
            _lista = ListarCarpeta(carpeta, incluirCarpetas: Directory.Exists(ruta) || !File.Exists(ruta));
            _indice = _lista.FindIndex(r => string.Equals(r, ruta, StringComparison.OrdinalIgnoreCase));
            if (_indice < 0) { _lista.Insert(0, ruta); _indice = 0; }
            return;
        }

        // Defensa adicional: sin una ruta explícita no hay nada que abrir.
        _lista = new List<string>();
        _indice = -1;
        _navegable = false;
    }

    private static List<string> ListarCarpeta(string carpeta, bool incluirCarpetas)
    {
        var res = new List<string>();
        try
        {
            var dir = new DirectoryInfo(carpeta);
            if (incluirCarpetas)
                res.AddRange(dir.EnumerateDirectories().Select(d => d.FullName));
            res.AddRange(dir.EnumerateFiles().Select(f => f.FullName));
            res.Sort(StringComparer.OrdinalIgnoreCase);
        }
        catch { }
        return res;
    }

    public void Navegar(int delta)
    {
        if (!_navegable || _lista.Count <= 1 || _indice < 0) return;
        int nuevo = ((_indice + delta) % _lista.Count + _lista.Count) % _lista.Count;
        _indice = nuevo;
        _ = AbrirEn(_indice);
    }

    public void TeclaEnVista(uint vk, bool combinacionEspacioV = false)
    {
        if (Visible && (combinacionEspacioV || !EntradaTeclado.InteractivoEnVisor))
            _ventana!.TeclaDesdeGancho(vk, combinacionEspacioV);
    }

    public void AlternarFijado()
    {
        if (Visible) _ventana!.AlternarFijado();
    }

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    public void RestaurarFocoOrigen()
    {
        if (_hwndOrigen != IntPtr.Zero)
        {
            try { SetForegroundWindow(_hwndOrigen); } catch { }
        }
    }

    public void Cerrar(bool restaurarFoco = false)
    {
        if (_ventana?.Fijado == true)
        {
            _ventana.AvisarQueEstaFijada();
            return;
        }
        _ventana?.Dormir();
        if (restaurarFoco) RestaurarFocoOrigen();
        EstadoCambio?.Invoke();
    }

    public void AbrirConApp()
    {
        string ruta = _rutaActual;
        if (ruta == "" || (!File.Exists(ruta) && !Directory.Exists(ruta))) return;
        try
        {
            Process.Start(new ProcessStartInfo(ruta) { UseShellExecute = true });
        }
        catch { }
    }

    /// <summary>Abre una entrada INTERNA del comprimido actual sin descomprimir al disco.</summary>
    public void ZipInterno(int indice, string ext, string nombre)
    {
        string ruta = _rutaActual;
        if (_ventana == null || ruta == "" || !File.Exists(ruta)) return;
        try
        {
            var (modo, _) = PreviewRouter.Clasificar("a." + ext);
            if (modo == ModoVista.ImagenNativa) modo = ModoVista.ImagenWeb; // interno: por el visor web
            if (modo == ModoVista.Html) modo = ModoVista.Texto;
            if (modo is ModoVista.Zip or ModoVista.Carpeta or ModoVista.Sqlite or ModoVista.ImagenExtendida) modo = ModoVista.Tarjeta;
            string esc(string s) => JsonEncoderEscape.Escape(s);
            string modoJs = modo.ToString().ToLowerInvariant();
            string json = "{\"modo\":\"" + modoJs + "\",\"ext\":" + esc(ext) + ",\"nombre\":" + esc(nombre) +
                          ",\"zipi\":" + indice + ",\"zipVolver\":1,\"zipNombre\":" + esc(Path.GetFileName(ruta)) +
                          ",\"tema\":\"" + _config.TemaEfectivo + "\",\"autogiro\":" + (_config.autogiro ? "true" : "false") + "}";
            _servidor.EstablecerEstadoDirecto(json);
            _ventana.EnviarEstadoAhora();
            ServidorAssets.Registrar("ZIP-INTERNO i=" + indice + " ext=" + ext);
        }
        catch (Exception ex)
        {
            ServidorAssets.Registrar("ZIP-INTERNO EXCEPCION: " + ex.Message);
        }
    }

    /// <summary>Regresa del archivo interno a la lista del comprimido.</summary>
    public void ZipVolver()
    {
        string ruta = _rutaActual;
        if (_ventana == null || ruta == "" || !File.Exists(ruta)) return;
        var (modo, _) = PreviewRouter.Clasificar(ruta);
        _servidor.EstablecerArchivo(ruta, modo, _config.TemaEfectivo, _config.autogiro);
        _ = _ventana.EnviarEstadoJson();
        ServidorAssets.Registrar("ZIP-VOLVER");
    }

    /// <summary>Abre un elemento de la carpeta visible sin salir de la ruta local.</summary>
    public void CarpetaInterna(string nombre)
    {
        if (!Directory.Exists(_rutaActual) || string.IsNullOrWhiteSpace(nombre)) return;
        try
        {
            string baseRuta = Path.GetFullPath(_rutaActual);
            string destino = Path.GetFullPath(Path.Combine(baseRuta, nombre));
            string prefijo = baseRuta.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!destino.StartsWith(prefijo, StringComparison.OrdinalIgnoreCase)) return;
            if (!File.Exists(destino) && !Directory.Exists(destino)) return;
            _historialCarpetas.Push(baseRuta);
            AbrirDestinoInterno(destino);
        }
        catch (Exception ex) { ServidorAssets.Registrar("CARPETA-INTERNA " + ex.Message); }
    }

    public void CarpetaVolver()
    {
        if (_historialCarpetas.Count == 0) return;
        AbrirDestinoInterno(_historialCarpetas.Pop());
    }

    private void AbrirDestinoInterno(string destino)
    {
        string padre = Path.GetDirectoryName(destino) ?? destino;
        _lista = ListarCarpeta(padre, incluirCarpetas: true);
        _indice = _lista.FindIndex(r => string.Equals(r, destino, StringComparison.OrdinalIgnoreCase));
        if (_indice < 0) { _lista.Insert(0, destino); _indice = 0; }
        _navegable = true;
        _navegacionInterna = true;
        _ = AbrirEn(_indice);
    }

    public void AlternarTema()
    {
        _config.AlternarTema();
        if (Visible && _rutaActual != "") _ = MostrarRuta(_rutaActual);
    }

    private System.Threading.Tasks.Task _inicializacion = System.Threading.Tasks.Task.CompletedTask;

    private async System.Threading.Tasks.Task AsegurarVentana()
    {
        ServidorAssets.Registrar("VENTANA: AsegurarVentana entra");
        if (_ventana == null)
        {
            ServidorAssets.Registrar("VENTANA: construyendo");
            var ventanaNueva = new PreviewWindow(this, _servidor, _config);
            _ventana = ventanaNueva;
            // Alt+F4 o un fallo del proceso del navegador cierra de verdad la ventana.
            // Nunca se vuelve a inicializar una instancia ya cerrada.
            ventanaNueva.Closed += (_, _) =>
            {
                if (!ReferenceEquals(_ventana, ventanaNueva)) return;
                _ventana = null;
                _inicializacion = System.Threading.Tasks.Task.CompletedTask;
                ServidorAssets.Registrar("VENTANA: instancia cerrada liberada");
            };
            ServidorAssets.Registrar("VENTANA: construida");
            _inicializacion = ventanaNueva.InicializarAsync();
            ServidorAssets.Registrar("VENTANA: inicializacion lanzada");
        }
        else if (_inicializacion.IsCompleted && !_ventana.NucleoListo)
        {
            // Un fallo de arranque no queda memorizado para siempre: la próxima
            // pulsación vuelve a intentar inicializar el mismo WebView2.
            ServidorAssets.Registrar("VENTANA: reintentando inicializacion");
            _inicializacion = _ventana.InicializarAsync();
        }
        await _inicializacion;
        ServidorAssets.Registrar("VENTANA: inicializacion esperada");
    }

    private async System.Threading.Tasks.Task AbrirEn(int idx)
    {
        try
        {
            if (idx < 0 || idx >= _lista.Count) return;
            // Capturar ruta e identidad ANTES de esperar: otra selección puede cambiar
            // la lista mientras WebView2 se inicializa.
            string ruta = _lista[idx];
            int solicitud = ++_secuenciaRuta;
            await AsegurarVentana();
            if (solicitud != _secuenciaRuta) return;
            await MostrarRuta(ruta, solicitud);
        }
        catch (Exception ex) { ServidorAssets.Registrar("APERTURA EXCEPCION: " + ex); }
    }

    private async System.Threading.Tasks.Task MostrarRuta(string ruta, int? solicitud = null)
    {
        int secuencia = solicitud ?? ++_secuenciaRuta;
        if (_navegacionInterna) _navegacionInterna = false;
        else _historialCarpetas.Clear();
        _servidor.VolverCarpeta = _historialCarpetas.Count > 0 && Directory.Exists(ruta);
        _rutaActual = ruta;
        var (modo, icono) = PreviewRouter.Clasificar(ruta);
        if (modo == ModoVista.Tarjeta && !File.Exists(ruta) && !Directory.Exists(ruta))
        {
            // la lista se quedó vieja
            if (_navegable) { Navegar(_indice >= 0 ? 1 : 0); return; }
        }
        _servidor.EstablecerArchivo(ruta, modo, _config.TemaEfectivo, _config.autogiro);
        if (secuencia != _secuenciaRuta) return;
        _ventana!.MostrarArchivo(ruta, modo, icono, ruta, _indice, _lista.Count, _navegable);
        EstadoCambio?.Invoke();
    }

    public string RutaActual => _rutaActual;
}
