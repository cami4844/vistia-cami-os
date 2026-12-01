using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Vistia.Core;

/// <summary>Resultado de leer una ventana de archivos: selección y/o carpeta actual.</summary>
public sealed class Seleccion
{
    public List<string> Rutas = new();
    public string Carpeta = "";
    public string Fuente = "";
    public IntPtr HwndVista;
}

/// <summary>
/// Lectura de la selección del Explorador por COM del Shell (Shell.Application +
/// IWebBrowser2 + Document.SelectedItems), la técnica universal y estable que usa
/// PowerShell/VBScript: sin vtables manuales (la cadena IShellBrowser/IShellView
/// portada a mano provocaba violación de acceso y tumbaba el proceso al presionar
/// espacio, 7.115). Todo en un hilo STA con tiempo límite: nada cuelga ni muere.
/// </summary>
public static class ShellSelection
{
    /// <summary>Tiempo máximo de la lectura COM (ms) antes de devolver sin selección.</summary>
    private const int TiempoLimiteMs = 4000;
    private static readonly SemaphoreSlim _comShell = new(1, 1);
    private static int _soloUiaHasta;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndAfter, string? clase, string? titulo);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hwnd, StringBuilder texto, int max);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDlgItem(IntPtr hwnd, int id);

    /// <summary>Shell y UIA compiten en paralelo; gana la primera ruta válida.</summary>
    public static Seleccion? Leer(IntPtr hwndFg, bool escritorio)
    {
        Seleccion? shellResultado = null, uiaResultado = null;
        int shellTerminado = 0;
        Thread CrearHilo(string nombre, ThreadStart accion)
        {
            var hilo = new Thread(accion) { IsBackground = true, Name = nombre };
            hilo.SetApartmentState(ApartmentState.STA);
            hilo.Start();
            return hilo;
        }

        var hiloUia = CrearHilo("Vistia-Seleccion-UIA", () =>
        {
            try { Volatile.Write(ref uiaResultado, LeerConUia(hwndFg, escritorio)); } catch { }
        });

        bool permitirShell = !escritorio && Volatile.Read(ref _soloUiaHasta) <= Environment.TickCount;
        bool semaforoTomado = false;
        Thread? hiloShell = null;
        try
        {
            if (permitirShell)
            {
                semaforoTomado = _comShell.Wait(TiempoLimiteMs);
                if (semaforoTomado)
                {
                    hiloShell = CrearHilo("Vistia-Seleccion-Shell", () =>
                    {
                        try { Volatile.Write(ref shellResultado, LeerConShell(hwndFg, escritorio)); }
                        catch (Exception ex) { ServidorAssets.Registrar("SELECCION EXCEPCION " + ex.Message); }
                        finally
                        {
                            Volatile.Write(ref shellTerminado, 1);
                            _comShell.Release();
                        }
                    });
                }
                else
                {
                    ServidorAssets.Registrar("SELECCION COM ocupada; continúa solo UIA");
                    Volatile.Write(ref _soloUiaHasta, Environment.TickCount + 10000);
                }
            }

            int inicio = Environment.TickCount;
            while (Environment.TickCount - inicio < TiempoLimiteMs)
            {
                var shell = Volatile.Read(ref shellResultado);
                var uia = Volatile.Read(ref uiaResultado);
                if (shell?.Rutas.Count > 0 || uia?.Rutas.Count > 0)
                {
                    var valida = shell?.Rutas.Count > 0 ? shell : uia;
                    ServidorAssets.Registrar("SELECCION fuente=" + valida!.Fuente + " rutas=" + valida.Rutas.Count);
                    return valida;
                }
                bool shellListo = !permitirShell || !semaforoTomado || Volatile.Read(ref shellTerminado) == 1;
                if (shellListo && hiloUia.Join(0)) break;
                Thread.Sleep(25);
            }
            ServidorAssets.Registrar("SELECCION sin ruta válida dentro del tiempo límite");
            if (permitirShell) Volatile.Write(ref _soloUiaHasta, Environment.TickCount + 10000);
            return null;
        }
        finally
        {
            if (semaforoTomado && hiloShell == null) _comShell.Release();
        }
    }

    /// <summary>Lectura por Shell.Application COM (hilo STA propio), con fallbacks
    /// gestionados para ventanas que este Windows aún no registra en Shell.Windows().</summary>
    private static Seleccion? LeerConShell(IntPtr hwndFg, bool escritorio)
    {
        ServidorAssets.Registrar("SHELL inicio");
        // Shell.Application: todos los RCW se liberan, también en errores/retornos.
        // UIA corre aparte, en paralelo, para que una API lenta no bloquee la otra.
        var tipo = Type.GetTypeFromProgID("Shell.Application");
        if (tipo != null)
        {
            dynamic? shell = null;
            dynamic? ventanas = null;
            try
            {
                shell = Activator.CreateInstance(tipo)!;
                ventanas = shell.Windows();
                for (int intento = 0; intento < 2; intento++)
                {
                    int total = ventanas.Count;
                    ServidorAssets.Registrar("SHELL ventanas=" + total);
                    for (int i = 0; i < total; i++)
                    {
                        dynamic? ventana = null;
                        dynamic? doc = null;
                        dynamic? items = null;
                        dynamic? carpeta = null;
                        dynamic? self = null;
                        try
                        {
                            ventana = ventanas.Item(i);
                            if ((int)ventana.HWND != hwndFg.ToInt32()) continue;
                            doc = ventana.Document;
                            var sel = new Seleccion { HwndVista = hwndFg, Fuente = "shell" };
                            try
                            {
                                carpeta = doc.Folder;
                                self = carpeta.Self;
                                if (self.Path is string c && Directory.Exists(c)) sel.Carpeta = c;
                            }
                            catch { }

                            items = doc.SelectedItems();
                            int n = items.Count;
                            ServidorAssets.Registrar("SHELL seleccion=" + n);
                            for (int j = 0; j < n; j++)
                            {
                                dynamic? item = null;
                                try
                                {
                                    item = items.Item(j);
                                    string? ruta = item.Path as string;
                                    if (string.IsNullOrEmpty(ruta) || ruta.StartsWith("::")) continue;
                                    if (File.Exists(ruta) || Directory.Exists(ruta)) sel.Rutas.Add(ruta);
                                }
                                finally { LiberarCom(item); }
                            }
                            if (sel.Carpeta != "" || sel.Rutas.Count > 0) return sel;
                            break;
                        }
                        catch { }
                        finally
                        {
                            LiberarCom(items);
                            LiberarCom(self);
                            LiberarCom(carpeta);
                            LiberarCom(doc);
                            LiberarCom(ventana);
                        }
                    }
                    Thread.Sleep(150);
                }
            }
            catch { }
            finally
            {
                LiberarCom(ventanas);
                LiberarCom(shell);
            }
        }

        ServidorAssets.Registrar("SHELL sin selección");
        return null;
    }

    private static Seleccion? LeerConUia(IntPtr hwndFg, bool escritorio)
    {
        // Búsqueda FILTRADA por ControlType.List: no se recorre el DirectUI completo.
        // TabListView expone la carpeta activa; la lista de archivos expone la selección.
        var fb = new Seleccion
        {
            HwndVista = hwndFg,
            Carpeta = escritorio ? Environment.GetFolderPath(Environment.SpecialFolder.Desktop) : ""
        };
        System.Windows.Automation.AutomationElement? raiz = null;
        try { raiz = System.Windows.Automation.AutomationElement.FromHandle(hwndFg); }
        catch { raiz = null; }

        if (raiz != null)
        {
            try
            {
                var listas = raiz.FindAll(System.Windows.Automation.TreeScope.Descendants,
                    new System.Windows.Automation.PropertyCondition(
                        System.Windows.Automation.AutomationElement.ControlTypeProperty,
                        System.Windows.Automation.ControlType.List));
                foreach (System.Windows.Automation.AutomationElement lista in listas)
                {
                    try
                    {
                        var patron = (System.Windows.Automation.SelectionPattern)lista.GetCurrentPattern(
                            System.Windows.Automation.SelectionPattern.Pattern);
                        var elegidos = patron.Current.GetSelection();
                        if (elegidos.Length == 0) continue;

                        if (lista.Current.AutomationId == "TabListView")
                        {
                            string pestana = elegidos[0].Current.Name;
                            if (pestana.Length > 3 && pestana.IndexOf(":\\", StringComparison.Ordinal) >= 0
                                && Directory.Exists(pestana))
                            {
                                fb.Carpeta = pestana;
                            }
                            continue;
                        }

                        foreach (System.Windows.Automation.AutomationElement item in elegidos)
                        {
                            string? nombre = null;
                            try
                            {
                                var valor = (System.Windows.Automation.ValuePattern)item.GetCurrentPattern(
                                    System.Windows.Automation.ValuePattern.Pattern);
                                nombre = valor.Current.Value;
                            }
                            catch
                            {
                                nombre = item.Current.Name;
                            }
                            AgregarRutaValida(fb, nombre);
                        }
                        if (fb.Rutas.Count > 0) break;
                    }
                    catch { }
                }
            }
            catch { }
        }

        if (fb.Carpeta == "" && !escritorio)
        {
            try
            {
                var titulo = new StringBuilder(512);
                GetWindowText(hwndFg, titulo, 512);
                string t = titulo.ToString();
                int corte = t.LastIndexOf(" - Explorador de archivos", StringComparison.Ordinal);
                if (corte > 0)
                {
                    string posible = t.Substring(0, corte).Trim();
                    if (Directory.Exists(posible)) fb.Carpeta = posible;
                }
            }
            catch { }
        }

        // Si la lista de archivos llegó antes que la pestaña, se repite ya con carpeta.
        if (fb.Rutas.Count == 0 && fb.Carpeta != "" && raiz != null)
        {
            try { AgregarRutasUia(raiz, fb); } catch { }
        }
        if (fb.Carpeta == "" && fb.Rutas.Count == 0) return null;
        fb.Fuente = escritorio ? "escritorio-uia" : fb.Rutas.Count > 0 ? "uia" : "carpeta";
        return fb;
    }

    private static void AgregarRutaValida(Seleccion seleccion, string? nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre)) return;
        string ruta = nombre.IndexOf(":\\", StringComparison.Ordinal) >= 0
            ? nombre : seleccion.Carpeta == "" ? "" : Path.Combine(seleccion.Carpeta, nombre);
        if (ruta != "" && (File.Exists(ruta) || Directory.Exists(ruta)) &&
            !seleccion.Rutas.Contains(ruta, StringComparer.OrdinalIgnoreCase))
        {
            seleccion.Rutas.Add(ruta);
        }
    }

    private static void AgregarRutasUia(System.Windows.Automation.AutomationElement raiz, Seleccion fb)
    {
        var listas = raiz.FindAll(System.Windows.Automation.TreeScope.Descendants,
            new System.Windows.Automation.PropertyCondition(
                System.Windows.Automation.AutomationElement.ControlTypeProperty,
                System.Windows.Automation.ControlType.List));
        foreach (System.Windows.Automation.AutomationElement lista in listas)
        {
            if (lista.Current.AutomationId == "TabListView") continue;
            try
            {
                var patron = (System.Windows.Automation.SelectionPattern)lista.GetCurrentPattern(
                    System.Windows.Automation.SelectionPattern.Pattern);
                foreach (var item in patron.Current.GetSelection())
                {
                    string nombre;
                    try
                    {
                        var valor = (System.Windows.Automation.ValuePattern)item.GetCurrentPattern(
                            System.Windows.Automation.ValuePattern.Pattern);
                        nombre = valor.Current.Value;
                    }
                    catch { nombre = item.Current.Name; }
                    if (string.IsNullOrEmpty(nombre)) continue;
                    string ruta = nombre.IndexOf(":\\", StringComparison.Ordinal) >= 0
                        ? nombre : Path.Combine(fb.Carpeta, nombre);
                    if ((File.Exists(ruta) || Directory.Exists(ruta)) &&
                        !fb.Rutas.Contains(ruta, StringComparer.OrdinalIgnoreCase)) fb.Rutas.Add(ruta);
                }
                if (fb.Rutas.Count > 0) break;
            }
            catch { }
        }
    }

    private static void LiberarCom(object? objeto)
    {
        if (objeto == null || !Marshal.IsComObject(objeto)) return;
        try { Marshal.FinalReleaseComObject(objeto); } catch { }
    }

    /// <summary>Encuentra la vista de íconos (SHELLDLL_DefView) bajo una ventana del escritorio.</summary>
    public static IntPtr BuscarDefView(IntPtr hwndFg)
    {
        IntPtr defView = FindWindowEx(hwndFg, IntPtr.Zero, "SHELLDLL_DefView", null);
        if (defView != IntPtr.Zero) return defView;
        // En Win11 la vista puede vivir en un WorkerW hermano
        for (IntPtr worker = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "WorkerW", null);
             worker != IntPtr.Zero;
             worker = FindWindowEx(IntPtr.Zero, worker, "WorkerW", null))
        {
            defView = FindWindowEx(worker, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (defView != IntPtr.Zero) return defView;
        }
        return IntPtr.Zero;
    }

    /// <summary>Lee rutas absolutas de un diálogo de abrir/guardar (#32770).</summary>
    public static Seleccion? LeerDeDialogo(IntPtr hwndDialogo)
    {
        var visual = LeerConUia(hwndDialogo, escritorio: false);
        if (visual?.Rutas.Count > 0)
        {
            visual.Fuente = "dialogo-uia";
            return visual;
        }
        var sel = new Seleccion { HwndVista = hwndDialogo, Fuente = "dialogo" };
        try
        {
            var texto = new StringBuilder(512);
            string? ruta = null;
            // caja de edición del diálogo (1148 es el clásico de abrir/guardar)
            IntPtr edicion = GetDlgItem(hwndDialogo, 1148);
            if (edicion != IntPtr.Zero)
            {
                GetWindowText(edicion, texto, 512);
                ruta = texto.ToString();
            }
            if (string.IsNullOrWhiteSpace(ruta)) return sel;

            // puede traer varias rutas entre comillas: "C:\a.txt" "C:\b.txt"
            var partes = new List<string>();
            if (ruta.StartsWith('"'))
            {
                foreach (var pedazo in ruta.Split('"'))
                    if (pedazo.Trim().Length > 0) partes.Add(pedazo);
            }
            else partes.Add(ruta);

            foreach (var p in partes)
            {
                try
                {
                    string expandida = Environment.ExpandEnvironmentVariables(p.Trim());
                    // Un nombre relativo al directorio de Vistia no prueba que sea
                    // el archivo del diálogo: mejor no abrir que abrir uno equivocado.
                    if (!Path.IsPathRooted(expandida)) continue;
                    string absoluto = Path.GetFullPath(expandida);
                    if (File.Exists(absoluto) || Directory.Exists(absoluto)) sel.Rutas.Add(absoluto);
                }
                catch { }
            }
        }
        catch { }
        return sel;
    }
}
