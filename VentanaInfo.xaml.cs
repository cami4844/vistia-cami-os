using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using Clipboard = System.Windows.Clipboard;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using Vistia.Core;

namespace Vistia;

public sealed record CampoInfo(string Clave, string Valor);

public partial class VentanaInfo : Window
{
    private readonly string _ruta;
    private readonly bool _oscuro;
    private List<CampoInfo> _campos = new();

    public VentanaInfo(string ruta, bool oscuro, bool siempreEncima)
    {
        InitializeComponent();
        _ruta = ruta;
        _oscuro = oscuro;
        Topmost = siempreEncima;
        AplicarTema();
        Campos.ItemsSource = new[] { new CampoInfo("Estado", "Leyendo información local…") };
        var area = SystemParameters.WorkArea;
        Left = area.Right - Width - 28;
        Top = area.Top + 42;
    }

    public void Actualizar(IEnumerable<CampoInfo> campos)
    {
        _campos = campos.ToList();
        Campos.ItemsSource = _campos;
    }

    private void AplicarTema()
    {
        var fondo = new SolidColorBrush(_oscuro ? Color.FromRgb(0x0D, 0x0E, 0x0F) : Color.FromRgb(0xF3, 0xF4, 0xF1));
        var panel = new SolidColorBrush(_oscuro ? Color.FromRgb(0x15, 0x17, 0x1A) : Color.FromRgb(0xFC, 0xFC, 0xFA));
        var campo = new SolidColorBrush(_oscuro ? Color.FromRgb(0x1C, 0x1F, 0x23) : Color.FromRgb(0xE9, 0xEB, 0xE6));
        var linea = new SolidColorBrush(_oscuro ? Color.FromRgb(0x2B, 0x30, 0x36) : Color.FromRgb(0xD2, 0xD6, 0xCD));
        var lineaFuerte = new SolidColorBrush(_oscuro ? Color.FromRgb(0x3D, 0x45, 0x4E) : Color.FromRgb(0xB1, 0xB8, 0xAC));
        var tinta = new SolidColorBrush(_oscuro ? Color.FromRgb(0xF2, 0xF0, 0xEA) : Color.FromRgb(0x2B, 0x24, 0x1C));
        var suave = new SolidColorBrush(_oscuro ? Color.FromRgb(0x9A, 0xA1, 0xAA) : Color.FromRgb(0x5F, 0x65, 0x5C));
        var acento = new SolidColorBrush(Color.FromRgb(0xFF, 0xC9, 0x3C));
        var acentoTexto = new SolidColorBrush(_oscuro ? Color.FromRgb(0xFF, 0xC9, 0x3C) : Color.FromRgb(0x7A, 0x56, 0x00));

        Background = fondo;
        Marco.Background = fondo;
        Marco.BorderBrush = lineaFuerte;
        Cabecera.Background = panel;
        Cabecera.BorderBrush = linea;
        Pie.Background = panel;
        Pie.BorderBrush = linea;
        Titulo.Foreground = tinta;
        AcentoInfo.Background = acento;
        TPieMarca.Foreground = suave;
        Resources["InfoFondo"] = panel;
        Resources["InfoCampo"] = campo;
        Resources["InfoTexto"] = tinta;
        Resources["InfoSuave"] = suave;
        Resources["InfoLinea"] = linea;
        Resources["InfoLineaFuerte"] = lineaFuerte;
        Resources["InfoAcento"] = acento;
        Resources["InfoAcentoTexto"] = acentoTexto;
        ScrollInfo.Background = fondo;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
    }

    private void Arrastrar(object sender, MouseButtonEventArgs e)
    {
        try { DragMove(); } catch { }
    }

    private void Cerrar_Click(object sender, RoutedEventArgs e) => Close();

    private void CopiarRuta_Click(object sender, RoutedEventArgs e)
    {
        try { Clipboard.SetText(_ruta); BCopiarRuta.Content = "Ruta copiada"; } catch { }
    }

    private void CopiarTodo_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var sb = new StringBuilder();
            foreach (var c in _campos) sb.Append(c.Clave).Append(": ").AppendLine(c.Valor);
            Clipboard.SetText(sb.ToString());
            BCopiarTodo.Content = "Información copiada";
        }
        catch { }
    }

    private void AbrirCarpeta_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + _ruta + "\"") { UseShellExecute = true });
        }
        catch { }
    }
}
