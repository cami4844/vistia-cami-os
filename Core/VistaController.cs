using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using MessageBox = System.Windows.MessageBox;

namespace Vistia.Core;

/// <summary>
/// Orquesta la vista: recibe el espacio, lee la selección, administra la lista
/// navegable de la carpeta, el historial atrás/adelante y le pasa las órdenes
/// a la ventana de vista.
/// </summary>
public sealed class VistaController
{
    private sealed class EntradaNav
    {
        public string Ruta = "";
        public List<string> Lista = new();
        public int Indice = -1;
        public bool Navegable;
        public bool EsZipInterno;
        public int ZipIndice;
        public string ZipExt = "";
        public string ZipNombre = "";
    }

    private const int MaxHistorial = 100;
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
    private (int Indice, string Ext, string Nombre)? _zipInterno;
    private bool _volverCarpetaSiguiente;
    private readonly List<EntradaNav> _atras = new();
    private readonly List<EntradaNav> _adelante = new();
    private bool _historialValido;

    public VistaController(Config config, ServidorAssets servidor)
    {
        _config = config;
        _servidor = servidor;
    }

    public event Action? EstadoCambio;

    public bool Visible => _ventana?.VisibleReal == true;
    public bool FijadoActual => _ventana?.Fijado == true;
    public bool PuedeAtras => _atras.Count > 0;
    public bool PuedeAdelante => _adelante.Count > 0;
    public bool NivelInterno => _zipInterno.HasValue;

    public async void Precalentar()
    {
        try { await AsegurarVentana(); }
        catch (Exception ex) { ServidorAssets.Registrar("PRECALENTAR EXCEPCION: " + ex.Message); }
    }

    /// <summary>
    /// Espacio pulsado en una ventana candidata, sin congelar la UI al leer COM.
    /// Con alternarSiVisible=false (Espacio+V) nunca cierra la vista existente:
    /// abre la selección actual en la misma ventana.
    /// </summary>
    public async System.Threading.Tasks.Task<bool> EspacioAsync(IntPtr hwndFg, string clase, bool alternarSiVisible = true)
    {
        int secuencia = ++_secuenciaActivacion;
        // Cualquier pulsación nueva invalida una apertura que aún estaba esperando.
        ++_secuenciaRuta;
        try
        {
            ServidorAssets.Registrar("ESPACIO clase=" + clase + " visible=" + Visible + " alternar=" + alternarSiVisible + " secuencia=" + secuencia);
            if (!EntradaTeclado.EsAperturaArchivosValida(hwndFg)) return false;
            if (alternarSiVisible && Visible)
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
            EmpujarActual();
            _zipInterno = null;
            _volverCarpetaSiguiente = false;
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
            bool mismaVisible = !_zipInterno.HasValue && _ventana?.VisibleReal == true &&
                                string.Equals(_rutaActual, ruta, StringComparison.OrdinalIgnoreCase);
            if (!mismaVisible) EmpujarActual();
            _zipInterno = null;
            _volverCarpetaSiguiente = false;
            _lista = new List<string> { ruta };
            _indice = 0;
            _navegable = false;
            // QA: --preview con lista de carpeta simula la selección desde el Explorador
            // (permite probar ←/→, historial, migas y subir sin depender del escritorio real).
            if (Environment.GetEnvironmentVariable("VISTIA_QA_LISTA") == "1")
            {
                string carpeta = Directory.Exists(ruta) ? (Path.GetDirectoryName(ruta) ?? ruta) : (Path.GetDirectoryName(ruta) ?? "");
                if (!string.IsNullOrEmpty(carpeta) && Directory.Exists(carpeta))
                {
                    _lista = ListarCarpeta(carpeta, incluirCarpetas: false);
                    int pos = _lista.FindIndex(r => string.Equals(r, ruta, StringComparison.OrdinalIgnoreCase));
                    if (pos >= 0) { _indice = pos; _navegable = true; }
                }
            }
            _hwndOrigen = IntPtr.Zero;
            int solicitud = ++_secuenciaRuta;
            await AsegurarVentana();
            if (solicitud != _secuenciaRuta || _ventana == null) return;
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
        if (nuevo == _indice && !_zipInterno.HasValue) return;
        EmpujarActual();
        _indice = nuevo;
        _zipInterno = null;
        _ = AbrirEn(_indice);
    }

    public void TeclaEnVista(uint vk)
    {
        if (Visible && !EntradaTeclado.InteractivoEnVisor)
            _ventana!.TeclaDesdeGancho(vk);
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
        var ventana = _ventana;
        ServidorAssets.Registrar("CERRAR pide ventana=" + (ventana != null) + " restaurar=" + restaurarFoco);
        if (ventana == null) return;
        if (ventana.Fijado)
        {
            ventana.AvisarQueEstaFijada();
            return;
        }
        // Se suelta la referencia ANTES de cerrar: un Deactivated o cualquier
        // llamada reentrante ya no encuentra ventana y no puede volver a cerrarla.
        _ventana = null;
        _inicializacion = System.Threading.Tasks.Task.CompletedTask;
        _zipInterno = null;
        _volverCarpetaSiguiente = false;
        _historialValido = false;
        _atras.Clear();
        _adelante.Clear();
        try { ventana.Dormir(); } catch (Exception ex) { ServidorAssets.Registrar("CERRAR EXCEPCION: " + ex.Message); }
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
        if (_ventana == null || _rutaActual == "" || !File.Exists(_rutaActual)) return;
        EmpujarActual();
        _zipInterno = (indice, ext, nombre);
        PublicarZipInterno();
    }

    /// <summary>Regresa del archivo interno a la lista del comprimido.</summary>
    public void ZipVolver() => Atras();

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
            EmpujarActual();
            _volverCarpetaSiguiente = true;
            AbrirConLista(destino);
        }
        catch (Exception ex) { ServidorAssets.Registrar("CARPETA-INTERNA " + ex.Message); }
    }

    public void CarpetaVolver() => Atras();

    public void AlternarTema()
    {
        _config.AlternarTema();
        RefrescarTemaActivo();
    }

    /// <summary>Fija un tema concreto (auto, claro u oscuro) y refresca la vista activa.</summary>
    public void EstablecerTema(string tema)
    {
        if (tema is not ("auto" or "claro" or "oscuro")) return;
        _config.tema = tema;
        _config.Guardar();
        RefrescarTemaActivo();
    }

    private void RefrescarTemaActivo()
    {
        if (!Visible) return;
        // El marco WPF cambia al instante, también dentro de un ZIP interno.
        _ventana?.RefrescarTemaVisual();
        if (_zipInterno.HasValue) { PublicarZipInterno(); return; }
        if (_rutaActual != "") _ = MostrarRuta(_rutaActual);
    }

    // ---------- historial atrás / adelante ----------

    private EntradaNav CapturarActual() => new()
    {
        Ruta = _rutaActual,
        Lista = _lista.ToList(),
        Indice = _indice,
        Navegable = _navegable,
        EsZipInterno = _zipInterno.HasValue,
        ZipIndice = _zipInterno?.Indice ?? 0,
        ZipExt = _zipInterno?.Ext ?? "",
        ZipNombre = _zipInterno?.Nombre ?? ""
    };

    private static bool Iguales(EntradaNav a, EntradaNav b) =>
        a.EsZipInterno == b.EsZipInterno && a.ZipIndice == b.ZipIndice &&
        string.Equals(a.Ruta, b.Ruta, StringComparison.OrdinalIgnoreCase);

    private void EmpujarActual()
    {
        if (!_historialValido)
        {
            // Sesión nueva: el historial anterior no se mezcla con la vista que abre.
            _atras.Clear();
            _adelante.Clear();
            return;
        }
        var actual = CapturarActual();
        if (_atras.Count == 0 || !Iguales(_atras[^1], actual))
        {
            _atras.Add(actual);
            while (_atras.Count > MaxHistorial) _atras.RemoveAt(0);
        }
        _adelante.Clear();
    }

    public void Atras()
    {
        if (_ventana == null || _atras.Count == 0) return;
        var destino = _atras[^1];
        _atras.RemoveAt(_atras.Count - 1);
        _adelante.Add(CapturarActual());
        Restaurar(destino);
    }

    public void Adelante()
    {
        if (_ventana == null || _adelante.Count == 0) return;
        var destino = _adelante[^1];
        _adelante.RemoveAt(_adelante.Count - 1);
        _atras.Add(CapturarActual());
        Restaurar(destino);
    }

    private void Restaurar(EntradaNav e)
    {
        _lista = e.Lista.ToList();
        _indice = _lista.Count == 0 ? -1 : Math.Clamp(e.Indice, 0, _lista.Count - 1);
        _navegable = e.Navegable;
        _rutaActual = e.Ruta;
        _zipInterno = e.EsZipInterno ? (e.ZipIndice, e.ZipExt, e.ZipNombre) : null;
        _volverCarpetaSiguiente = false;
        if (e.EsZipInterno) { PublicarZipInterno(); return; }
        _ = MostrarRuta(e.Ruta);
    }

    /// <summary>Abre una ruta o carpeta como vista nueva, con su lista de hermanos.</summary>
    private void AbrirConLista(string destino)
    {
        string full = Path.GetFullPath(destino);
        bool esCarpeta = Directory.Exists(full);
        string recorte = full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string? padre = esCarpeta ? Path.GetDirectoryName(recorte) : Path.GetDirectoryName(full);
        if (string.IsNullOrEmpty(padre)) padre = full;
        _lista = ListarCarpeta(padre, incluirCarpetas: true);
        _indice = _lista.FindIndex(r => string.Equals(r, full, StringComparison.OrdinalIgnoreCase));
        if (_indice < 0) { _lista.Insert(0, full); _indice = 0; }
        _navegable = true;
        _zipInterno = null;
        _ = AbrirEn(_indice);
    }

    /// <summary>Navega a una ruta elegida en las migas de pan.</summary>
    public void NavRuta(string ruta)
    {
        if (_ventana == null || string.IsNullOrWhiteSpace(ruta)) return;
        ruta = ruta.Trim();
        if (!File.Exists(ruta) && !Directory.Exists(ruta)) return;
        EmpujarActual();
        AbrirConLista(ruta);
    }

    /// <summary>Sube a la carpeta que contiene el archivo, comprimido o carpeta actual.</summary>
    public void Subir()
    {
        if (_ventana == null || string.IsNullOrEmpty(_rutaActual)) return;
        string baseRuta = _rutaActual;
        string recorte = baseRuta.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string? padre = Directory.Exists(baseRuta) ? Path.GetDirectoryName(recorte) : Path.GetDirectoryName(baseRuta);
        if (string.IsNullOrEmpty(padre) || string.Equals(padre, recorte, StringComparison.OrdinalIgnoreCase)) return;
        if (!Directory.Exists(padre)) return;
        EmpujarActual();
        AbrirConLista(padre);
    }

    private void PublicarZipInterno()
    {
        if (_ventana == null || _zipInterno is not { } z) return;
        string ruta = _rutaActual;
        if (ruta == "" || !File.Exists(ruta)) return;
        try
        {
            var (modo, _) = PreviewRouter.Clasificar("a." + z.Ext);
            if (modo == ModoVista.ImagenNativa) modo = ModoVista.ImagenWeb;
            if (modo == ModoVista.Html) modo = ModoVista.Texto;
            if (modo is ModoVista.Zip or ModoVista.Carpeta or ModoVista.Sqlite or ModoVista.ImagenExtendida) modo = ModoVista.Tarjeta;
            string esc(string s) => JsonEncoderEscape.Escape(s);
            string modoJs = modo.ToString().ToLowerInvariant();
            _servidor.NavJson = ConstruirNavJson();
            bool editable = EdicionTexto.EsEditableExtension(z.Ext) && modo is ModoVista.Texto or ModoVista.Markdown or ModoVista.Hoja;
            string json = "{\"modo\":\"" + modoJs + "\",\"ext\":" + esc(z.Ext) + ",\"nombre\":" + esc(z.Nombre) +
                          ",\"zipi\":" + z.Indice + ",\"zipVolver\":1,\"zipNombre\":" + esc(Path.GetFileName(ruta)) +
                          ",\"editable\":" + (editable ? "true" : "false") + ",\"editableDirecto\":false" +
                          ",\"tema\":\"" + _config.TemaEfectivo + "\",\"autogiro\":" + (_config.autogiro ? "true" : "false") + "}";
            _servidor.EstablecerEstadoDirecto(json);
            _historialValido = true;
            _ventana.EnviarEstadoAhora();
            _ventana.ActualizarNav(_servidor.NavJson);
            ServidorAssets.Registrar("ZIP-INTERNO i=" + z.Indice + " ext=" + z.Ext);
        }
        catch (Exception ex)
        {
            ServidorAssets.Registrar("ZIP-INTERNO EXCEPCION: " + ex.Message);
        }
    }

    private static void AgregarCarpetas(List<(string T, string? Ruta)> migas, string carpeta)
    {
        if (string.IsNullOrWhiteSpace(carpeta)) return;
        string full;
        try { full = Path.GetFullPath(carpeta); } catch { return; }
        string? raiz = Path.GetPathRoot(full);
        if (string.IsNullOrEmpty(raiz)) return;
        var partes = new List<(string T, string Ruta)>();
        string etiquetaRaiz = raiz.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (etiquetaRaiz.Length == 0) etiquetaRaiz = raiz;
        partes.Add((etiquetaRaiz, raiz));
        string resto = full.Substring(raiz.Length).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (resto.Length > 0)
        {
            string acum = raiz;
            foreach (var seg in resto.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries))
            {
                acum = Path.Combine(acum, seg);
                partes.Add((seg, acum));
            }
        }
        const int max = 5;
        if (partes.Count > max)
        {
            // Se conservan las últimas max-1 carpetas; «…» enlaza al ancestro
            // inmediatamente anterior al primer tramo visible (no a uno visible).
            int inicio = partes.Count - max + 1;
            int indiceOculto = inicio - 1;
            migas.Add(("…", indiceOculto >= 0 ? partes[indiceOculto].Ruta : null));
            for (int i = inicio; i < partes.Count; i++) migas.Add(partes[i]);
        }
        else migas.AddRange(partes);
    }

    private string ConstruirNavJson()
    {
        if (string.IsNullOrEmpty(_rutaActual)) return "";
        var migas = new List<(string T, string? Ruta)>();
        string actual = _rutaActual;
        if (_zipInterno is { } z)
        {
            AgregarCarpetas(migas, Path.GetDirectoryName(actual) ?? "");
            migas.Add((Path.GetFileName(actual), actual));
            migas.Add((z.Nombre, null));
        }
        else if (Directory.Exists(actual))
        {
            string recorte = actual.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string? padre = Path.GetDirectoryName(recorte);
            AgregarCarpetas(migas, padre ?? "");
            string nombre = Path.GetFileName(recorte);
            migas.Add((string.IsNullOrEmpty(nombre) ? actual : nombre, null));
        }
        else
        {
            AgregarCarpetas(migas, Path.GetDirectoryName(actual) ?? "");
            migas.Add((Path.GetFileName(actual), null));
        }
        bool puedeSubir = false;
        try
        {
            string recorteSubir = actual.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string? padreSubir = Directory.Exists(actual) ? Path.GetDirectoryName(recorteSubir) : Path.GetDirectoryName(actual);
            puedeSubir = !string.IsNullOrEmpty(padreSubir) && Directory.Exists(padreSubir);
        }
        catch { }
        var sb = new StringBuilder();
        sb.Append("{\"puedeAtras\":").Append(_atras.Count > 0 ? "true" : "false")
          .Append(",\"puedeAdelante\":").Append(_adelante.Count > 0 ? "true" : "false")
          .Append(",\"puedeSubir\":").Append(puedeSubir ? "true" : "false")
          .Append(",\"migas\":[");
        for (int i = 0; i < migas.Count; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append("{\"t\":").Append(JsonEncoderEscape.Escape(migas[i].T));
            if (migas[i].Ruta is { } r && i < migas.Count - 1)
                sb.Append(",\"ruta\":").Append(JsonEncoderEscape.Escape(r));
            sb.Append('}');
        }
        sb.Append("]}");
        return sb.ToString();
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
                _zipInterno = null;
                _historialValido = false;
                _atras.Clear();
                _adelante.Clear();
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
            if (solicitud != _secuenciaRuta || _ventana == null) return;
            await MostrarRuta(ruta, solicitud);
        }
        catch (Exception ex) { ServidorAssets.Registrar("APERTURA EXCEPCION: " + ex); }
    }

    private System.Threading.Tasks.Task MostrarRuta(string ruta, int? solicitud = null)
    {
        int secuencia = solicitud ?? ++_secuenciaRuta;
        var (modo, icono) = PreviewRouter.Clasificar(ruta);
        if (modo == ModoVista.Tarjeta && !File.Exists(ruta) && !Directory.Exists(ruta) && _navegable && _lista.Count > 1)
        {
            // La lista se quedó vieja (borraron o movieron el archivo): saltar al
            // siguiente hermano existente sin dejar basura en el historial.
            int baseIdx = _indice < 0 ? 0 : _indice;
            for (int paso = 1; paso < _lista.Count; paso++)
            {
                int candidato = (baseIdx + paso) % _lista.Count;
                string alternativa = _lista[candidato];
                if (!File.Exists(alternativa) && !Directory.Exists(alternativa)) continue;
                _indice = candidato;
                _ = AbrirEn(candidato);
                return System.Threading.Tasks.Task.CompletedTask;
            }
        }
        _rutaActual = ruta;
        _servidor.VolverCarpeta = _volverCarpetaSiguiente;
        _volverCarpetaSiguiente = false;
        _servidor.NavJson = ConstruirNavJson();
        _servidor.EstablecerArchivo(ruta, modo, _config.TemaEfectivo, _config.autogiro);
        if (secuencia != _secuenciaRuta) return System.Threading.Tasks.Task.CompletedTask;
        if (_ventana == null) return System.Threading.Tasks.Task.CompletedTask;
        _ventana.MostrarArchivo(ruta, modo, icono, ruta, _indice, _lista.Count, _navegable);
        _historialValido = true;
        _ventana.ActualizarNav(_servidor.NavJson);
        EstadoCambio?.Invoke();
        return System.Threading.Tasks.Task.CompletedTask;
    }

    public string RutaActual => _rutaActual;
}
