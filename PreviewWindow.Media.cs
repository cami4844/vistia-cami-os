using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Vistia.Core;

namespace Vistia;

/// <summary>Estado visual de pantalla completa, separado del ciclo de vida del visor.</summary>
public partial class PreviewWindow
{
    private const uint SwpMostrarMonitor = 0x0040; // SWP_SHOWWINDOW
    private static readonly IntPtr MonitorMasCercano = new(2);

    [StructLayout(LayoutKind.Sequential)]
    private struct RectNativo { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int cbSize;
        public RectNativo rcMonitor;
        public RectNativo rcWork;
        public uint dwFlags;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, IntPtr flags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    private bool _pantallaCompleta;
    private WindowState _estadoAnterior;
    private double _izquierdaAnterior, _arribaAnterior, _anchoAnterior, _altoAnterior;
    private Visibility _barraAnterior;

    public bool EnPantallaCompleta => _pantallaCompleta;

    public void AlternarPantallaCompleta()
    {
        if (_cerrando || _cerrada) return;
        if (_pantallaCompleta) SalirPantallaCompleta();
        else EntrarPantallaCompleta();
    }

    public void EntrarPantallaCompleta()
    {
        if (_cerrando || _cerrada || _pantallaCompleta) return;
        _estadoAnterior = WindowState;
        _izquierdaAnterior = Left; _arribaAnterior = Top;
        _anchoAnterior = Width; _altoAnterior = Height;
        _barraAnterior = Barra.Visibility;
        _pantallaCompleta = true;
        Barra.Visibility = Visibility.Collapsed;
        Topmost = true;
        ServidorAssets.Registrar("PANTALLA entra estadoPrevio=" + _estadoAnterior + " " + _izquierdaAnterior + "," + _arribaAnterior + " " + _anchoAnterior + "x" + _altoAnterior);
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        var info = new MonitorInfo { cbSize = Marshal.SizeOf<MonitorInfo>() };
        IntPtr monitor = hwnd != IntPtr.Zero ? MonitorFromWindow(hwnd, MonitorMasCercano) : IntPtr.Zero;
        if (monitor != IntPtr.Zero && GetMonitorInfo(monitor, ref info))
        {
            // Cubre el monitor completo, incluida la barra de tareas.
            WindowState = WindowState.Normal;
            SetWindowPos(hwnd, HwndTopmost,
                info.rcMonitor.Left, info.rcMonitor.Top,
                info.rcMonitor.Right - info.rcMonitor.Left,
                info.rcMonitor.Bottom - info.rcMonitor.Top,
                SwpMostrarMonitor);
        }
        else
        {
            WindowState = WindowState.Maximized;
        }
    }

    public void SalirPantallaCompleta()
    {
        // Si la ventana ya se está cerrando, no se toca WindowState/Visibility:
        // WPF lanza InvalidOperationException al modificar una ventana en cierre.
        if (_cerrando || _cerrada || !_pantallaCompleta) return;
        _pantallaCompleta = false;
        ServidorAssets.Registrar("PANTALLA sale estadoPrevio=" + _estadoAnterior + " actual=" + WindowState + " cerrando=" + _cerrando);
        Barra.Visibility = _barraAnterior;
        // El estado actual de fijado manda, aunque se haya cambiado en fullscreen.
        Topmost = _fijado;
        WindowState = _estadoAnterior;
        Left = _izquierdaAnterior; Top = _arribaAnterior;
        Width = _anchoAnterior; Height = _altoAnterior;
    }
}
