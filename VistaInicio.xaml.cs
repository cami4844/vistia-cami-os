using System;
using System.Reflection;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using Vistia.Core;

namespace Vistia;

/// <summary>
/// Ventana de inicio: estado del servicio y prueba de archivos sin ir al Explorador.
/// Cerrarla NO apaga la aplicación (sigue en la bandeja).
/// </summary>
public partial class VistaInicio : Window
{
    /// <summary>Pide abrir una ruta en la vista (la App la enlaza al controlador).</summary>
    public Action<string>? AlProbarRuta;
    public Action? AlReiniciar;

    private Func<bool> _estaActiva = () => true;
    private Action<bool> _alPausar = _ => { };
    private Func<bool> _autoinicioActual = () => false;
    private Action<bool> _alAutoinicio = _ => { };
    private Action _alSalir = () => { };
    private bool _silencioAutoinicio;

    private static readonly Color Asfalto = Color.FromRgb(0x0D, 0x0E, 0x0F);
    private static readonly Color Tinta = Color.FromRgb(0x2B, 0x24, 0x1C);
    private static readonly Color Dorado = Color.FromRgb(0xFF, 0xC9, 0x3C);

    public VistaInicio()
    {
        InitializeComponent();
        TVersion.Text = VersionCorta();
        AplicarTema();
    }

    public static string VersionCorta()
    {
        var v = Assembly.GetExecutingAssembly().GetName().Version;
        return v == null ? "v1.3.0" : $"v{v.Major}.{v.Minor}.{v.Build}";
    }

    private void AplicarTema()
    {
        bool oscuro = Config.Cargar().TemaEfectivo == "oscuro";
        var fondo = new SolidColorBrush(oscuro ? Asfalto : Color.FromRgb(0xF3, 0xF4, 0xF1));
        var barra = new SolidColorBrush(oscuro ? Color.FromRgb(0x15, 0x17, 0x1A) : Color.FromRgb(0xFC, 0xFC, 0xFA));
        var panel = new SolidColorBrush(oscuro ? Color.FromRgb(0x15, 0x17, 0x1A) : Color.FromRgb(0xFF, 0xFF, 0xFF));
        var campo = new SolidColorBrush(oscuro ? Color.FromRgb(0x1C, 0x1F, 0x23) : Color.FromRgb(0xE9, 0xEB, 0xE6));
        var linea = new SolidColorBrush(oscuro ? Color.FromRgb(0x2B, 0x30, 0x36) : Color.FromRgb(0xD2, 0xD6, 0xCD));
        var lineaFuerte = new SolidColorBrush(oscuro ? Color.FromRgb(0x3D, 0x45, 0x4E) : Color.FromRgb(0xB1, 0xB8, 0xAC));
        var tinta = new SolidColorBrush(oscuro ? Color.FromRgb(0xF2, 0xF0, 0xEA) : Tinta);
        var suave = new SolidColorBrush(oscuro ? Color.FromRgb(0x9A, 0xA1, 0xAA) : Color.FromRgb(0x5F, 0x65, 0x5C));
        var acento = new SolidColorBrush(Dorado);
        var acentoTexto = new SolidColorBrush(oscuro ? Dorado : Color.FromRgb(0x7A, 0x56, 0x00));
        var exito = new SolidColorBrush(oscuro ? Color.FromRgb(0x76, 0xF7, 0x5E) : Color.FromRgb(0x1F, 0x7A, 0x2F));
        var atencion = new SolidColorBrush(oscuro ? Color.FromRgb(0xFF, 0x76, 0x2B) : Color.FromRgb(0xBF, 0x4C, 0x09));

        Background = fondo;
        Marco.Background = fondo;
        Marco.BorderBrush = lineaFuerte;
        Cabecera.Background = barra;
        Cabecera.BorderBrush = linea;
        Pie.Background = barra;
        Pie.BorderBrush = linea;
        TTitulo.Foreground = tinta;
        TSubtitulo.Foreground = suave;
        TarjetaEstado.Background = panel;
        TarjetaEstado.BorderBrush = lineaFuerte;
        TEstado.Foreground = tinta;
        TEstadoDetalle.Foreground = suave;
        TSeccionAtajos.Foreground = acentoTexto;
        TFormatos.Foreground = suave;
        TMarca.Foreground = suave;
        foreach (var atajo in new[] { TA1, TA2, TA3, TA4, TA5, TA6 }) atajo.Foreground = suave;
        EtiquetaVersion.Background = acento;
        TVersion.Foreground = new SolidColorBrush(Tinta);
        CAutoinicio.Foreground = tinta;
        BPausar.Foreground = tinta;
        BPausar.BorderBrush = lineaFuerte;
        BPausar.Background = campo;
        BReiniciar.Foreground = tinta;
        BReiniciar.BorderBrush = lineaFuerte;
        BReiniciar.Background = campo;
        BSalir.Foreground = tinta;
        BSalir.BorderBrush = lineaFuerte;
        BSalir.Background = campo;
        Resources["BotonFondo"] = campo;
        Resources["BotonTexto"] = tinta;
        Resources["BotonLinea"] = lineaFuerte;
        Resources["BotonHover"] = new SolidColorBrush(oscuro ? Color.FromRgb(0x26, 0x2A, 0x30) : Color.FromRgb(0xEE, 0xF0, 0xEA));
        Resources["BotonPresion"] = new SolidColorBrush(oscuro ? Color.FromRgb(0x33, 0x38, 0x3F) : Color.FromRgb(0xE2, 0xE5, 0xDD));
        Resources["Acento"] = acento;
        Resources["AcentoTexto"] = acentoTexto;
        Resources["SobreAcento"] = new SolidColorBrush(Tinta);
        Punto.Fill = _estaActiva() ? exito : atencion;
        FranjaEstado.Background = _estaActiva() ? exito : atencion;
        if (!_estaActiva()) TEstadoDetalle.Foreground = atencion;
    }

    public void Conectar(Func<bool> estaActiva, Action<bool> alPausar,
                         Func<bool> autoinicioActual, Action<bool> alAutoinicio, Action alSalir)
    {
        _estaActiva = estaActiva;
        _alPausar = alPausar;
        _autoinicioActual = autoinicioActual;
        _alAutoinicio = alAutoinicio;
        _alSalir = alSalir;
        _silencioAutoinicio = true;
        CAutoinicio.IsChecked = autoinicioActual();
        _silencioAutoinicio = false;
        Refrescar();
    }

    public void Refrescar()
    {
        AplicarTema();
        bool activa = _estaActiva();
        TEstado.Text = activa ? "Servicio activo" : "Servicio pausado";
        TEstadoDetalle.Text = activa
            ? "Pulsa Espacio sobre un archivo para verlo al instante"
            : "La activación con Espacio está en pausa; reanúdala cuando quieras";
        BPausar.Content = activa ? "Pausar" : "Reanudar";
    }

    private void ProbarClick(object sender, RoutedEventArgs e)
    {
        var dlg = new System.Windows.Forms.OpenFileDialog
        {
            Title = "Elegir un archivo para la vista previa",
            Filter = "Modelos 3D|*.stl;*.glb;*.gltf;*.obj;*.ply;*.fbx;*.3ds;*.dae;*.3mf" +
                     "|Imágenes|*.png;*.jpg;*.jpeg;*.gif;*.webp;*.bmp;*.tiff" +
                     "|Documentos|*.pdf;*.docx;*.xlsx;*.pptx;*.csv" +
                     "|Texto y código|*.txt;*.md;*.py;*.js;*.html;*.css;*.json" +
                     "|Todos los archivos|*.*"
        };
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            AlProbarRuta?.Invoke(dlg.FileName);
    }

    private void PausarClick(object sender, RoutedEventArgs e)
    {
        _alPausar(_estaActiva()); // si está activa -> pausar; si pausada -> reanudar
        Refrescar();
    }

    private void AutoinicioChange(object sender, RoutedEventArgs e)
    {
        if (_silencioAutoinicio) return;
        _alAutoinicio(CAutoinicio.IsChecked == true);
    }

    private void ReiniciarClick(object sender, RoutedEventArgs e) => AlReiniciar?.Invoke();

    private void CerrarInicio_Click(object sender, RoutedEventArgs e) => Close();

    private void SalirClick(object sender, RoutedEventArgs e) => _alSalir();

    private void Arrastrar(object sender, MouseButtonEventArgs e)
    {
        try { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); } catch { }
    }
}
