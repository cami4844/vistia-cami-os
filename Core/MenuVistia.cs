using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Vistia.Core;

/// <summary>Menú de bandeja con la identidad Asfalto de Vistia: grafito, dorado y bordes rectos.</summary>
public sealed class MenuVistia : ContextMenuStrip
{
    public MenuVistia()
    {
        BackColor = Color.FromArgb(0x15, 0x17, 0x1A);
        ForeColor = Color.FromArgb(0xF2, 0xF0, 0xEA);
        Font = new Font("Segoe UI Variable Text", 10F, FontStyle.Regular, GraphicsUnit.Point);
        ShowImageMargin = false;
        ShowCheckMargin = true;
        Padding = new Padding(5);
        DropShadowEnabled = true;
        Renderer = new RenderizadorVistia();
        Redondear();
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        Redondear();
    }

    protected override void OnItemAdded(ToolStripItemEventArgs e)
    {
        base.OnItemAdded(e);
        e.Item.Padding = new Padding(8, 5, 8, 5);
    }

    private void Redondear()
    {
        if (Width <= 0 || Height <= 0) return;
        // Radio 8 px: menú tonal coherente con los menús WPF, sin esquinas duras.
        using var ruta = GeometriaMenu.Ruta(new Rectangle(0, 0, Width, Height), 8);
        Region?.Dispose();
        Region = new Region(ruta);
    }
}

internal static class GeometriaMenu
{
    public static GraphicsPath Ruta(Rectangle area, int radio)
    {
        int d = Math.Max(2, radio * 2);
        var ruta = new GraphicsPath();
        ruta.AddArc(area.X, area.Y, d, d, 180, 90);
        ruta.AddArc(area.Right - d, area.Y, d, d, 270, 90);
        ruta.AddArc(area.Right - d, area.Bottom - d, d, d, 0, 90);
        ruta.AddArc(area.X, area.Bottom - d, d, d, 90, 90);
        ruta.CloseFigure();
        return ruta;
    }
}

internal sealed class RenderizadorVistia : ToolStripProfessionalRenderer
{
    private static readonly Color Tinta = Color.FromArgb(0xF2, 0xF0, 0xEA);
    private static readonly Color Suave = Color.FromArgb(0x8A, 0x91, 0x9B);
    private static readonly Color Dorado = Color.FromArgb(0xFF, 0xC9, 0x3C);
    private static readonly Color SobreAcento = Color.FromArgb(0x2B, 0x24, 0x1C);

    public RenderizadorVistia() : base(new ColoresVistia()) { }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (!e.Item.Selected)
        {
            base.OnRenderMenuItemBackground(e);
            return;
        }
        var area = e.Item.ContentRectangle;
        area.Inflate(-1, 0);
        if (area.Width <= 0 || area.Height <= 0) return;
        e.Graphics.SmoothingMode = SmoothingMode.None;
        using var brocha = new SolidBrush(e.Item.Enabled ? Dorado : Color.FromArgb(0x2B, 0x30, 0x36));
        e.Graphics.FillRectangle(brocha, area);
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        if (!e.Item.Enabled) e.TextColor = Suave;
        else if (e.Item.Selected) e.TextColor = SobreAcento;
        else e.TextColor = Tinta;
        e.TextFont = e.Item.Selected && e.Item.Enabled
            ? new Font(e.TextFont, FontStyle.Bold)
            : e.TextFont;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        var area = e.Item.ContentRectangle;
        int y = area.Top + area.Height / 2;
        using var lapiz = new Pen(Color.FromArgb(0x2B, 0x30, 0x36));
        e.Graphics.DrawLine(lapiz, area.Left + 8, y, area.Right - 8, y);
    }
}

internal sealed class ColoresVistia : ProfessionalColorTable
{
    public override Color MenuBorder => Color.FromArgb(0x3D, 0x45, 0x4E);
    public override Color ToolStripDropDownBackground => Color.FromArgb(0x15, 0x17, 0x1A);
    public override Color ImageMarginGradientBegin => Color.FromArgb(0x15, 0x17, 0x1A);
    public override Color ImageMarginGradientMiddle => Color.FromArgb(0x15, 0x17, 0x1A);
    public override Color ImageMarginGradientEnd => Color.FromArgb(0x15, 0x17, 0x1A);
    public override Color MenuItemSelected => Color.FromArgb(0xFF, 0xC9, 0x3C);
    public override Color MenuItemBorder => Color.Transparent;
    public override Color CheckBackground => Color.FromArgb(0x1C, 0x1F, 0x23);
    public override Color CheckSelectedBackground => Color.FromArgb(0xFF, 0xC9, 0x3C);
    public override Color CheckPressedBackground => Color.FromArgb(0xFF, 0xC9, 0x3C);
    public override Color SeparatorDark => Color.FromArgb(0x2B, 0x30, 0x36);
    public override Color SeparatorLight => Color.FromArgb(0x2B, 0x30, 0x36);
}
