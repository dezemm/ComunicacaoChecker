using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace ComunicacaoChecker;

/// <summary>
/// Sistema visual v2 ("Painel de rota"): tokens de cor, tipografia, espaço, raio, ícones e tons de estado.
/// Valores idênticos aos de design/direcao-visual.md e design/mockups/base.css. Em alto contraste, o Windows define as cores.
/// </summary>
internal static class CheckerTheme
{
    // Barra (título do Windows + app bar).
    public static Color Navy => ColorFor(0x0F1A2A, SystemColors.Window);
    public static Color NavyRaised => ColorFor(0x1B2A3F, SystemColors.Control);
    public static Color NavyHover => ColorFor(0x24364F, SystemColors.Control);
    public static Color NavyPressed => ColorFor(0x2D4160, SystemColors.Control);
    public static Color NavyLine => ColorFor(0x5A6F8E, SystemColors.WindowText);
    public static Color NavyDivider => ColorFor(0x2C3E57, SystemColors.WindowText);
    public static Color OnNavy => ColorFor(0xF3F6FA, SystemColors.WindowText);
    public static Color OnNavyMuted => ColorFor(0xA9B6C8, SystemColors.WindowText);
    public static Color Signal => ColorFor(0x2FD3C0, SystemColors.Highlight);
    // Neutros.
    public static Color Canvas => ColorFor(0xF3F5F8, SystemColors.Window);
    public static Color Surface => ColorFor(0xFFFFFF, SystemColors.Window);
    public static Color SurfaceAlt => ColorFor(0xF8FAFC, SystemColors.Window);
    public static Color SurfaceHover => ColorFor(0xF5F8FC, SystemColors.Control);
    public static Color SurfacePressed => ColorFor(0xEBF0F6, SystemColors.Control);
    public static Color Line => ColorFor(0xDCE2E9, SystemColors.WindowText);
    public static Color LineHover => ColorFor(0xB7C2CF, SystemColors.WindowText);
    public static Color LineButton => ColorFor(0xC5CEDA, SystemColors.WindowText);
    public static Color LineStrong => ColorFor(0x7B8799, SystemColors.WindowText);
    public static Color Rail => ColorFor(0xAEB9C7, SystemColors.WindowText);
    public static Color Ink => ColorFor(0x161E2A, SystemColors.WindowText);
    public static Color Muted => ColorFor(0x4C5868, SystemColors.WindowText);
    public static Color Subtle => ColorFor(0x56626F, SystemColors.WindowText);
    // Acento: a única cor de interação.
    public static Color Blue => ColorFor(0x0B5CC5, SystemColors.Highlight);
    public static Color BlueHover => ColorFor(0x094EA8, SystemColors.Highlight);
    public static Color BluePressed => ColorFor(0x073F88, SystemColors.Highlight);
    public static Color Focus => ColorFor(0x0B5CC5, SystemColors.Highlight);
    public static Color Tint => ColorFor(0xE7EFFB, SystemColors.Control);
    public static Color Disabled => ColorFor(0xEEF1F4, SystemColors.Control);
    public static Color DisabledLine => ColorFor(0xD5DBE2, SystemColors.GrayText);
    public static Color DisabledText => ColorFor(0x7D8794, SystemColors.GrayText);
    // Estados: frente / fundo / linha.
    public static Color Positive => ColorFor(0x12703A, SystemColors.WindowText);
    public static Color PositiveFill => ColorFor(0xE5F3EA, SystemColors.Window);
    public static Color PositiveLine => ColorFor(0x9FD3B0, SystemColors.WindowText);
    public static Color PositiveNode => ColorFor(0x1A8445, SystemColors.WindowText);
    public static Color Warning => ColorFor(0x7A5200, SystemColors.WindowText);
    public static Color WarningFill => ColorFor(0xFFF5D6, SystemColors.Window);
    public static Color WarningHover => ColorFor(0xFFEDB8, SystemColors.Control);
    public static Color WarningLine => ColorFor(0xE2B93B, SystemColors.WindowText);
    public static Color WarningIcon => ColorFor(0x9A6700, SystemColors.WindowText);
    public static Color Error => ColorFor(0xB3261E, SystemColors.WindowText);
    public static Color ErrorFill => ColorFor(0xFCEBEA, SystemColors.Window);
    public static Color ErrorLine => ColorFor(0xEFB0AA, SystemColors.WindowText);
    public static Color Neutral => ColorFor(0x44505F, SystemColors.WindowText);
    public static Color NeutralFill => ColorFor(0xEDF0F4, SystemColors.Window);
    public static Color NeutralLine => ColorFor(0xCBD3DD, SystemColors.WindowText);
    // Manutenção: "esta ação altera o Windows".
    public static Color Maintenance => ColorFor(0x8C3B00, SystemColors.WindowText);
    public static Color MaintenanceFill => ColorFor(0xFFF3E8, SystemColors.Window);
    public static Color MaintenanceHover => ColorFor(0xFFF1E4, SystemColors.Control);
    public static Color MaintenancePressed => ColorFor(0xFFE6D2, SystemColors.Control);
    public static Color MaintenanceZone => ColorFor(0xFFF8F1, SystemColors.Window);
    public static Color MaintenanceZoneLine => ColorFor(0xEFCFB0, SystemColors.WindowText);
    public static Color MaintenanceCardLine => ColorFor(0xE9C3A0, SystemColors.WindowText);
    public static Color MaintenanceLine => ColorFor(0xC4691F, SystemColors.WindowText);
    public static Color MaintenanceStripe => ColorFor(0xC2570C, SystemColors.WindowText);
    public static Color MaintenanceSolid => ColorFor(0xA84A06, SystemColors.Highlight);
    public static Color MaintenanceSolidHover => ColorFor(0x8F3F05, SystemColors.Highlight);
    public static Color MaintenanceSolidPressed => ColorFor(0x7A3604, SystemColors.Highlight);
    public static Color MaintenanceNote => ColorFor(0x5E3A1A, SystemColors.WindowText);
    // Terminal (saída técnica).
    public static Color Terminal => ColorFor(0x0F1A2A, SystemColors.Window);
    public static Color TerminalText => ColorFor(0xDCE5F0, SystemColors.WindowText);

    // Tipografia: Segoe UI Variable no Windows 11, Segoe UI no Windows 10; Cascadia Mono ou Consolas.
    private static readonly HashSet<string> Families = LoadFamilies();
    private static readonly string Text = Pick("Segoe UI Variable Text", "Segoe UI");
    private static readonly string TextSemibold = Pick("Segoe UI Variable Text Semibold", "Segoe UI Semibold");
    private static readonly string DisplaySemibold = Pick("Segoe UI Variable Display Semibold", "Segoe UI Semibold");
    private static readonly string MonoFamily = Pick("Cascadia Mono", "Consolas");
    /// <summary>Segoe Fluent Icons (Windows 11) com fallback automático para Segoe MDL2 Assets (Windows 10).</summary>
    public static readonly string IconFamily = Pick("Segoe Fluent Icons", "Segoe MDL2 Assets");

    public static readonly Font Display = new(DisplaySemibold, 21f);
    public static readonly Font DisplayCompact = new(DisplaySemibold, 15f);
    public static readonly Font Heading = new(DisplaySemibold, 15f);
    public static readonly Font HeadingCompact = new(DisplaySemibold, 12.75f);
    public static readonly Font Section = new(DisplaySemibold, 11.25f);
    public static readonly Font Body = new(Text, 10.5f);
    public static readonly Font Strong = new(TextSemibold, 10.5f);
    public static readonly Font Card = new(TextSemibold, 10.5f);
    public static readonly Font CardLarge = new(DisplaySemibold, 12f);
    public static readonly Font ListName = new(TextSemibold, 9.75f);
    public static readonly Font Caption = new(Text, 9f);
    public static readonly Font CaptionStrong = new(TextSemibold, 9f);
    public static readonly Font Brand = new(DisplaySemibold, 10.5f);
    public static readonly Font HeaderSection = new(TextSemibold, 10.5f);
    public static readonly Font HeaderSectionSmall = new(TextSemibold, 9.75f);
    public static readonly Font Mono = new(MonoFamily, 9.5f);
    public static readonly Font MonoSmall = new(MonoFamily, 9f);
    public static readonly Font SymbolLarge = new(IconFamily, 16.5f);
    public static readonly Font Symbol = new(IconFamily, 13.5f);
    public static readonly Font SymbolButton = new(IconFamily, 12f);
    public static readonly Font SymbolNav = new(IconFamily, 10.5f);
    public static readonly Font SymbolSmall = new(IconFamily, 9f);
    public static readonly Font SymbolTiny = new(IconFamily, 7.5f);

    // Espaço em px lógicos (96 DPI), escala base 4. Raio único de 6 px; selos 4 px.
    public const int Gutter = 32;
    public const int GutterCompact = 12;
    public const int Gap = 8;
    public const int SectionGap = 16;
    public const int CompactWidth = 640;
    public const int MaxContentWidth = 1088;
    public const int Radius = 6;
    public const int RadiusBadge = 4;
    public const int ControlHeight = 36;
    /// <summary>Margem interna dos botões: o anel de foco é desenhado nela, sem invadir o vizinho.</summary>
    public const int FocusInset = 2;

    // Ícones (mesmos codepoints nas duas fontes).
    public const string GlyphCheck = "";
    public const string GlyphError = "";
    public const string GlyphWarning = "";
    public const string GlyphInfo = "";
    public const string GlyphStop = "";
    public const string GlyphTimer = "";
    public const string GlyphChevron = "";
    public const string GlyphShield = "";
    public const string GlyphSearch = "";
    public const string GlyphPlay = "";
    public const string GlyphBack = "";
    public const string GlyphHome = "";
    public const string GlyphRefresh = "";
    public const string GlyphRoute = "";
    public const string GlyphReport = "";
    public const string GlyphSave = "";
    public const string GlyphCopy = "";
    public const string GlyphHistory = "";
    public const string GlyphView = "";
    public const string GlyphClose = "";
    public const string GlyphPower = "";

    internal const TextFormatFlags SingleLine = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine |
        TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
    /// <summary>Medição em uma linha, sem reticências: com EndEllipsis e Size.Empty o Windows mede o texto já truncado.</summary>
    internal const TextFormatFlags MeasureLine = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;

    public static Color ColorFor(int rgb, Color accessible) => SystemInformation.HighContrast
        ? accessible : Color.FromArgb(unchecked((int)0xFF000000) | rgb);

    private static HashSet<string> LoadFamilies()
    {
        using var installed = new InstalledFontCollection();
        return installed.Families.Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }
    private static string Pick(string preferred, string fallback) => Families.Contains(preferred) ? preferred : fallback;

    internal enum Tone { Neutral, Positive, Warning, Error }

    /// <summary>Classificação visual do estado de uma etapa. Só apresentação: não altera o estado gravado.</summary>
    public static Tone ToneFor(Step step) => step.Status switch
    {
        "Resposta HTTP" when System.Text.RegularExpressions.Regex.IsMatch(step.Summary, @"\bHTTP [45]\d\d\b") => Tone.Warning,
        "Concluído" or "Salvo" or "Resposta HTTP" or "Já habilitado" => Tone.Positive,
        "Pendente" or "Aguardando configuração" or "Inconclusivo" or "Tempo esgotado" or "Atenção" or "Sem resposta ICMP" or "Perda parcial" => Tone.Warning,
        _ when step.Status.Contains("Falha") || step.Status == "Inválido" => Tone.Error,
        _ => Tone.Neutral
    };

    public static Color Foreground(Tone tone) => tone switch
    {
        Tone.Positive => Positive, Tone.Warning => Warning, Tone.Error => Error, _ => Neutral
    };

    public static Color Fill(Tone tone) => tone switch
    {
        Tone.Positive => PositiveFill, Tone.Warning => WarningFill, Tone.Error => ErrorFill, _ => NeutralFill
    };

    public static Color Outline(Tone tone) => tone switch
    {
        Tone.Positive => PositiveLine, Tone.Warning => WarningLine, Tone.Error => ErrorLine, _ => NeutralLine
    };

    /// <summary>Marcador do estado, para nunca depender só da cor.</summary>
    public static string GlyphFor(Step step) => step.Status switch
    {
        "Cancelado" => GlyphStop,
        "Tempo esgotado" => GlyphTimer,
        _ => ToneFor(step) switch
        {
            Tone.Positive => GlyphCheck, Tone.Warning => GlyphWarning, Tone.Error => GlyphError, _ => GlyphInfo
        }
    };

    public static GraphicsPath Rounded(Rectangle rect, int radius)
    {
        var path = new GraphicsPath();
        var diameter = Math.Min(radius * 2, Math.Min(rect.Width, rect.Height));
        if (diameter <= 1) { path.AddRectangle(rect); return path; }
        path.AddArc(rect.Left, rect.Top, diameter, diameter, 180, 90);
        path.AddArc(rect.Right - diameter, rect.Top, diameter, diameter, 270, 90);
        path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(rect.Left, rect.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void Fill(Graphics graphics, Rectangle rectangle, Color color)
    {
        using var brush = new SolidBrush(color);
        graphics.FillRectangle(brush, rectangle);
    }

    public static void FillRounded(Graphics graphics, Rectangle rectangle, int radius, Color color)
    {
        using var path = Rounded(rectangle, radius);
        using var brush = new SolidBrush(color);
        graphics.FillPath(brush, path);
    }

    public static void StrokeRounded(Graphics graphics, Rectangle rectangle, int radius, Color color, float width = 1)
    {
        using var path = Rounded(rectangle, radius);
        using var pen = new Pen(color, width) { Alignment = PenAlignment.Inset };
        graphics.DrawPath(pen, path);
    }

    public static void Glyph(Graphics graphics, string glyph, Font font, Rectangle bounds, Color color) =>
        TextRenderer.DrawText(graphics, glyph, font, bounds, color, SingleLine | TextFormatFlags.HorizontalCenter);

    /// <summary>Selo de estado: fundo, borda, ícone e texto. Retorna a largura usada.</summary>
    public static int Badge(Graphics g, string text, string glyph, Tone tone, Rectangle area, int dpi, bool fit = true)
    {
        var height = Scale(22, dpi);
        var icon = Scale(14, dpi);
        var width = TextRenderer.MeasureText(g, text, CaptionStrong, Size.Empty, MeasureLine).Width + icon + Scale(22, dpi);
        if (fit) width = Math.Min(width, area.Width);
        var badge = new Rectangle(area.Left, area.Top + (area.Height - height) / 2, width, height);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var outline = new Rectangle(badge.X, badge.Y, badge.Width - 1, badge.Height - 1);
        FillRounded(g, outline, Scale(RadiusBadge, dpi), Fill(tone));
        StrokeRounded(g, outline, Scale(RadiusBadge, dpi), Outline(tone));
        var color = Foreground(tone);
        Glyph(g, glyph, SymbolSmall, new Rectangle(badge.Left + Scale(6, dpi), badge.Top, icon, badge.Height), color);
        TextRenderer.DrawText(g, text, CaptionStrong,
            new Rectangle(badge.Left + Scale(6, dpi) + icon + Scale(4, dpi), badge.Top, Math.Max(0, badge.Width - icon - Scale(16, dpi)), badge.Height),
            color, SingleLine);
        return width;
    }

    public static int Scale(int value, int dpi) => Math.Max(1, (int)Math.Round(value * dpi / 96d));

    /// <summary>Windows 11: barra de título na cor da app bar. Windows 10 ou alto contraste: nada muda (falha silenciosa).</summary>
    public static void ApplyTitleBar(Form form)
    {
        if (SystemInformation.HighContrast || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)) return;
        try
        {
            var caption = ColorRef(Navy);
            var text = ColorRef(OnNavy);
            _ = DwmSetWindowAttribute(form.Handle, 35, ref caption, sizeof(int)); // DWMWA_CAPTION_COLOR
            _ = DwmSetWindowAttribute(form.Handle, 36, ref text, sizeof(int));    // DWMWA_TEXT_COLOR
            _ = DwmSetWindowAttribute(form.Handle, 34, ref caption, sizeof(int)); // DWMWA_BORDER_COLOR
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
        static int ColorRef(Color c) => c.R | c.G << 8 | c.B << 16;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}

/// <summary>Painel com buffer duplo para reduzir cintilação ao trocar de tela e ao rolar.</summary>
internal sealed class BufferedPanel : Panel
{
    public BufferedPanel() { DoubleBuffered = true; ResizeRedraw = true; }
}

internal class BufferedFlowPanel : FlowLayoutPanel
{
    public BufferedFlowPanel() { DoubleBuffered = true; }
}

/// <summary>
/// Painel único de lista (redes): células separadas por linhas de 1 px e borda externa.
/// As células desenham as linhas internas; o painel desenha a moldura.
/// </summary>
internal sealed class ListPanel : BufferedFlowPanel
{
    public ListPanel() { ResizeRedraw = true; BackColor = CheckerTheme.Surface; Padding = new Padding(1); }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        foreach (Control child in Controls) child.Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(CheckerTheme.Line);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }
}

/// <summary>Moldura de 1 px para controles nativos sem borda própria (tabela, prévia de diálogo).</summary>
internal sealed class FrameHost : Panel
{
    public FrameHost(Control inner, Color line)
    {
        BackColor = line;
        Padding = new Padding(1);
        inner.Dock = DockStyle.Fill;
        inner.Margin = Padding.Empty;
        Controls.Add(inner);
        TabStop = false;
    }
}

/// <summary>Aviso com faixa lateral, borda e ícone. O texto do rótulo fica intacto.</summary>
internal sealed class NoticeLabel : Label
{
    public bool IsError { get; init; }

    public NoticeLabel() { DoubleBuffered = true; }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (SystemInformation.HighContrast) { base.OnPaint(e); return; }
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? CheckerTheme.Canvas);
        var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
        var line = IsError ? CheckerTheme.ErrorLine : CheckerTheme.WarningLine;
        CheckerTheme.FillRounded(g, bounds, Scale(CheckerTheme.Radius), BackColor);
        CheckerTheme.StrokeRounded(g, bounds, Scale(CheckerTheme.Radius), line);
        using (var clip = CheckerTheme.Rounded(bounds, Scale(CheckerTheme.Radius)))
        {
            g.SetClip(clip);
            CheckerTheme.Fill(g, new Rectangle(0, 0, Scale(4), Height), IsError ? CheckerTheme.Error : line);
            g.ResetClip();
        }
        var icon = new Rectangle(Scale(14), Padding.Top, Scale(18), TextRenderer.MeasureText(g, "A", Font).Height);
        CheckerTheme.Glyph(g, IsError ? CheckerTheme.GlyphError : CheckerTheme.GlyphWarning, CheckerTheme.SymbolButton, icon,
            IsError ? CheckerTheme.Error : CheckerTheme.WarningIcon);
        var text = new Rectangle(Padding.Left, Padding.Top, Width - Padding.Horizontal, Height - Padding.Vertical);
        TextRenderer.DrawText(g, Text, Font, text, ForeColor,
            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.Left | TextFormatFlags.Top);
    }

    private int Scale(int value) => CheckerTheme.Scale(value, DeviceDpi);
}

/// <summary>Subtítulo de seção com ícone opcional à esquerda e selo opcional à direita (ex.: "Somente leitura").</summary>
internal sealed class SectionLabel : Label
{
    public string Glyph { get; init; } = "";
    public Color GlyphColor { get; init; } = CheckerTheme.Ink;
    public string Badge { get; init; } = "";
    public string BadgeGlyph { get; init; } = "";
    public bool BadgeMaintenance { get; init; }

    public SectionLabel() { DoubleBuffered = true; AutoSize = true; }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var text = TextRenderer.MeasureText(Text, Font, Size.Empty, CheckerTheme.MeasureLine);
        var width = text.Width + (Glyph.Length != 0 ? Scale(24) : 0);
        if (Badge.Length != 0) width += Scale(10) + BadgeWidth() + Scale(2);
        return new Size(width + Padding.Horizontal, Math.Max(text.Height, Scale(26)) + Padding.Vertical);
    }

    private int BadgeWidth() => TextRenderer.MeasureText(Badge, CheckerTheme.CaptionStrong, Size.Empty, CheckerTheme.MeasureLine).Width +
        (BadgeGlyph.Length != 0 ? Scale(18) : 0) + Scale(16);

    protected override void OnPaint(PaintEventArgs e)
    {
        if (SystemInformation.HighContrast) { base.OnPaint(e); return; }
        var g = e.Graphics;
        g.Clear(BackColor);
        var area = new Rectangle(Padding.Left, Padding.Top, Width - Padding.Horizontal, Height - Padding.Vertical);
        var x = area.Left;
        if (Glyph.Length != 0)
        {
            CheckerTheme.Glyph(g, Glyph, CheckerTheme.SymbolButton, new Rectangle(x, area.Top, Scale(18), area.Height), GlyphColor);
            x += Scale(24);
        }
        var textWidth = TextRenderer.MeasureText(g, Text, Font, Size.Empty, CheckerTheme.MeasureLine).Width;
        TextRenderer.DrawText(g, Text, Font, new Rectangle(x, area.Top, Math.Min(textWidth, area.Right - x), area.Height), ForeColor, CheckerTheme.SingleLine);
        if (Badge.Length == 0) return;
        x += textWidth + Scale(10);
        var badge = new Rectangle(x, area.Top + (area.Height - Scale(22)) / 2, Math.Min(BadgeWidth(), Math.Max(0, area.Right - x)), Scale(22));
        if (badge.Width <= Scale(20)) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var fill = BadgeMaintenance ? CheckerTheme.MaintenanceFill : CheckerTheme.NeutralFill;
        var line = BadgeMaintenance ? CheckerTheme.MaintenanceLine : CheckerTheme.NeutralLine;
        var ink = BadgeMaintenance ? CheckerTheme.Maintenance : CheckerTheme.Neutral;
        var outline = new Rectangle(badge.X, badge.Y, badge.Width - 1, badge.Height - 1);
        CheckerTheme.FillRounded(g, outline, Scale(CheckerTheme.RadiusBadge), fill);
        CheckerTheme.StrokeRounded(g, outline, Scale(CheckerTheme.RadiusBadge), line);
        var left = badge.Left + Scale(8);
        if (BadgeGlyph.Length != 0)
        {
            CheckerTheme.Glyph(g, BadgeGlyph, CheckerTheme.SymbolSmall, new Rectangle(left, badge.Top, Scale(14), badge.Height), ink);
            left += Scale(18);
        }
        TextRenderer.DrawText(g, Badge, CheckerTheme.CaptionStrong, new Rectangle(left, badge.Top, badge.Right - left - Scale(6), badge.Height),
            ink, CheckerTheme.SingleLine);
    }

    private int Scale(int value) => CheckerTheme.Scale(value, DeviceDpi);
}

/// <summary>Rótulo com ícone na margem esquerda (rodapé).</summary>
internal sealed class GlyphLabel : Label
{
    private string glyph = "";
    public string Glyph { get => glyph; set { if (glyph == value) return; glyph = value; Invalidate(); } }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (SystemInformation.HighContrast || Glyph.Length == 0) { base.OnPaint(e); return; }
        e.Graphics.Clear(BackColor);
        CheckerTheme.Glyph(e.Graphics, Glyph, CheckerTheme.SymbolNav, new Rectangle(0, 0, Scale(18), Height), CheckerTheme.Muted);
        TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(Scale(26), 0, Width - Scale(26), Height), ForeColor, CheckerTheme.SingleLine);
    }

    private int Scale(int value) => CheckerTheme.Scale(value, DeviceDpi);
}

/// <summary>Símbolo da marca na app bar: dois nós ligados por um pulso, desenhado em vetor (nítido em qualquer DPI).</summary>
internal sealed class BrandMark : Control
{
    /// <summary>Ícone do aplicativo (assets/icone.ico), desenhado no tamanho do controle.</summary>
    public Image? Picture { get; set; }

    public BrandMark()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw |
            ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
        TabStop = false;
        AccessibleRole = AccessibleRole.Graphic;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        var size = Math.Min(Width, Height);
        if (size < 8 || Picture is null) return;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.DrawImage(Picture, new Rectangle((Width - size) / 2, (Height - size) / 2, size, size));
    }
}

/// <summary>
/// Caminho de navegação na app bar (ex.: PDV › Fidelidade › Comunicação com o BIG).
/// <see cref="Label.Text"/> continua sendo o título completo da seção; o caminho é só apresentação.
/// </summary>
internal sealed class RouteLabel : Label
{
    private string[] trail = [];
    private string current = "";
    private bool compact;
    private bool divider = true;

    public RouteLabel() { DoubleBuffered = true; ResizeRedraw = true; }

    public void SetRoute(string[] past, string now, bool isCompact, bool showDivider)
    {
        trail = past;
        current = now;
        compact = isCompact;
        divider = showDivider;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (SystemInformation.HighContrast) { base.OnPaint(e); return; }
        var g = e.Graphics;
        g.Clear(BackColor);
        var x = 0;
        if (divider && !compact)
        {
            CheckerTheme.Fill(g, new Rectangle(0, (Height - Scale(24)) / 2, 1, Scale(24)), CheckerTheme.NavyDivider);
            x = Scale(12);
        }
        var available = Width - x;
        if (available <= Scale(8) || current.Length == 0) return;
        var currentWidth = TextRenderer.MeasureText(g, current, CheckerTheme.HeaderSection, Size.Empty, CheckerTheme.MeasureLine).Width;
        if (compact || currentWidth > available)
        {
            // Só a seção atual, em até duas linhas: nada some atrás de reticências na largura mínima.
            var font = CheckerTheme.HeaderSection;
            var flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
            var size = TextRenderer.MeasureText(g, current, font, new Size(available, int.MaxValue), flags);
            if (size.Height > Height - Scale(4))
            {
                font = CheckerTheme.HeaderSectionSmall;
                size = TextRenderer.MeasureText(g, current, font, new Size(available, int.MaxValue), flags);
            }
            var height = Math.Min(size.Height, Height);
            TextRenderer.DrawText(g, current, font, new Rectangle(x, (Height - height) / 2, available, height), CheckerTheme.OnNavy, flags);
            return;
        }
        var separator = Scale(22);
        var widths = trail.Select(t => TextRenderer.MeasureText(g, t, CheckerTheme.Body, Size.Empty, CheckerTheme.MeasureLine).Width).ToArray();
        var first = trail.Length;
        var used = currentWidth;
        while (first > 0 && used + widths[first - 1] + separator <= available) { first--; used += widths[first] + separator; }
        for (var i = first; i < trail.Length; i++)
        {
            TextRenderer.DrawText(g, trail[i], CheckerTheme.Body, new Rectangle(x, 0, widths[i], Height), CheckerTheme.OnNavyMuted, CheckerTheme.SingleLine);
            x += widths[i];
            CheckerTheme.Glyph(g, CheckerTheme.GlyphChevron, CheckerTheme.SymbolTiny, new Rectangle(x, 0, separator, Height),
                CheckerTheme.ColorFor(0x6F819B, SystemColors.WindowText));
            x += separator;
        }
        TextRenderer.DrawText(g, current, CheckerTheme.HeaderSection, new Rectangle(x, 0, Width - x, Height), CheckerTheme.OnNavy, CheckerTheme.SingleLine);
    }

    private int Scale(int value) => CheckerTheme.Scale(value, DeviceDpi);
}

/// <summary>Indicador compacto de atividade (64 × 4), no lugar da barra de progresso nativa.</summary>
internal sealed class ActivityBar : Control
{
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 50 };
    private int phase;

    public ActivityBar()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        TabStop = false;
        AccessibleRole = AccessibleRole.ProgressBar;
        timer.Tick += (_, _) => { phase = (phase + 3) % 134; Invalidate(); };
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        timer.Enabled = Visible;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) timer.Dispose();
        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? CheckerTheme.Surface);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var bar = Scale(4);
        var track = new Rectangle(0, (Height - bar) / 2, Width - 1, bar);
        CheckerTheme.FillRounded(g, track, bar / 2, SystemInformation.HighContrast ? SystemColors.Control : CheckerTheme.Tint);
        var segment = track.Width * 34 / 100;
        var left = track.Left - segment + (track.Width + segment) * phase / 134;
        g.SetClip(track);
        CheckerTheme.FillRounded(g, new Rectangle(left, track.Top, segment, bar), bar / 2,
            SystemInformation.HighContrast ? SystemColors.Highlight : CheckerTheme.Blue);
        g.ResetClip();
    }

    private int Scale(int value) => CheckerTheme.Scale(value, DeviceDpi);
}

/// <summary>Moldura de campo editável: borda com presença (3:1), anel de foco de 2 px e ícone opcional de busca.</summary>
internal sealed class FieldHost : Panel
{
    private readonly TextBox field;
    private readonly bool search;

    public FieldHost(TextBox field, bool search)
    {
        this.field = field;
        this.search = search;
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = CheckerTheme.Surface;
        TabStop = false;
        field.BorderStyle = BorderStyle.None;
        field.BackColor = CheckerTheme.Surface;
        field.GotFocus += (_, _) => Invalidate();
        field.LostFocus += (_, _) => Invalidate();
        Controls.Add(field);
        Cursor = Cursors.IBeam;
        Click += (_, _) => field.Focus();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        var left = Scale(search ? 38 : 14);
        field.SetBounds(left, (Height - field.Height) / 2, Math.Max(10, Width - left - Scale(14)), field.Height);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? CheckerTheme.Canvas);
        var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
        CheckerTheme.FillRounded(g, bounds, Scale(CheckerTheme.Radius), CheckerTheme.Surface);
        var focused = field.Focused;
        CheckerTheme.StrokeRounded(g, bounds, Scale(CheckerTheme.Radius),
            focused ? CheckerTheme.Focus : CheckerTheme.LineStrong, focused ? Scale(2) : 1);
        if (search)
            CheckerTheme.Glyph(g, CheckerTheme.GlyphSearch, CheckerTheme.SymbolNav, new Rectangle(Scale(12), 0, Scale(18), Height), CheckerTheme.Muted);
    }

    private int Scale(int value) => CheckerTheme.Scale(value, DeviceDpi);
}

internal sealed class CheckerButton : Button
{
    internal enum Appearance { Secondary, Primary, Navigation, Warning, Maintenance, MaintenanceSolid, Danger }
    public Appearance Look { get; set; }
    /// <summary>Cartão: bloco de ícone, título, descrição opcional e seta.</summary>
    public bool IsCard { get; set; }
    /// <summary>Célula da lista de redes (nome e host), dentro de um <see cref="ListPanel"/>.</summary>
    public bool IsListItem { get; set; }
    /// <summary>Linha de ação de largura total (atividade recente, manutenção).</summary>
    public bool IsRow { get; set; }
    /// <summary>O clique abre outra tela de seleção (seta de avanço), em vez de executar um teste.</summary>
    public bool Opens { get; set; }
    public string Glyph { get; set; } = "";
    public string StateCode { get; set; } = "";
    /// <summary>Cor por trás do botão quando ele está sobre uma zona pintada (ex.: zona de manutenção).</summary>
    public Color? Backdrop { get; set; }
    private bool hovered;
    private bool keyboardPressed;

    public CheckerButton()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
    }

    /// <summary>Texto exibido: a seta "←" do Voltar vira ícone; o Text do botão não muda.</summary>
    private string Caption => Text.StartsWith('←') ? Text.TrimStart('←', ' ') : Text;
    private string LeadGlyph => Glyph.Length != 0 ? Glyph : Text.StartsWith('←') ? CheckerTheme.GlyphBack :
        Look == Appearance.Navigation && Text == "Home" ? CheckerTheme.GlyphHome : "";

    public override Size GetPreferredSize(Size proposedSize)
    {
        if (IsCard || IsListItem || IsRow || SystemInformation.HighContrast) return base.GetPreferredSize(proposedSize);
        var text = TextRenderer.MeasureText(Caption, Font, Size.Empty, CheckerTheme.MeasureLine);
        var glyph = LeadGlyph.Length != 0 ? Scale(Look == Appearance.Navigation ? 22 : 24) : 0;
        var width = Padding.Horizontal + glyph + text.Width + Scale(CheckerTheme.FocusInset) * 2;
        var height = Math.Max(MinimumSize.Height, text.Height + Padding.Vertical);
        return new Size(Math.Max(width, MinimumSize.Width), height);
    }

    protected override void OnMouseEnter(EventArgs e) { hovered = true; base.OnMouseEnter(e); Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { hovered = false; base.OnMouseLeave(e); Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Invalidate(); }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); Invalidate(); }
    protected override void OnKeyDown(KeyEventArgs e) { keyboardPressed = e.KeyCode == Keys.Space; base.OnKeyDown(e); Invalidate(); }
    protected override void OnKeyUp(KeyEventArgs e) { keyboardPressed = false; base.OnKeyUp(e); Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { keyboardPressed = false; base.OnLostFocus(e); Invalidate(); }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (SystemInformation.HighContrast) { base.OnPaint(e); return; }
        var g = e.Graphics;
        g.Clear(Backdrop ?? Parent?.BackColor ?? CheckerTheme.Canvas);
        if (ClientSize.Width < 6 || ClientSize.Height < 6) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var pressed = keyboardPressed || (hovered && Capture && MouseButtons == MouseButtons.Left);
        if (IsListItem) { PaintListItem(g, pressed); return; }

        var (fill, stroke, ink, accent) = Colors(pressed);
        var inset = Scale(CheckerTheme.FocusInset);
        var box = new Rectangle(inset, inset, Width - inset * 2 - 1, Height - inset * 2 - 1);
        var radius = Scale(CheckerTheme.Radius);
        CheckerTheme.FillRounded(g, box, radius, fill);
        CheckerTheme.StrokeRounded(g, box, radius, stroke);
        if (Focused && ShowFocusCues)
            CheckerTheme.StrokeRounded(g, new Rectangle(0, 0, Width - 1, Height - 1), radius + inset,
                Look == Appearance.Navigation ? CheckerTheme.OnNavy : CheckerTheme.Focus, Scale(2));

        var content = Rectangle.Inflate(box, -Scale(IsCard ? 12 : IsRow ? 14 : 12), 0);
        if (Opens && Enabled)
        {
            CheckerTheme.Glyph(g, CheckerTheme.GlyphChevron, CheckerTheme.SymbolSmall,
                new Rectangle(content.Right - Scale(14), box.Top, Scale(14), box.Height), CheckerTheme.Muted);
            content.Width -= Scale(24);
        }
        if (IsCard || StateCode.Length != 0) { PaintCard(g, content, box, ink, accent); return; }
        var lead = LeadGlyph;
        if (IsRow)
        {
            if (lead.Length != 0)
            {
                CheckerTheme.Glyph(g, lead, CheckerTheme.SymbolButton, new Rectangle(content.Left, box.Top, Scale(20), box.Height), accent);
                content.X += Scale(32);
                content.Width -= Scale(32);
            }
            DrawWrapped(g, Caption, Font, content, ink, TextFormatFlags.Left);
            return;
        }
        // Botão comum: ícone + texto centralizados.
        var caption = Caption;
        var textWidth = TextRenderer.MeasureText(g, caption, Font, Size.Empty, CheckerTheme.MeasureLine).Width;
        var glyphWidth = lead.Length != 0 ? Scale(Look == Appearance.Navigation ? 22 : 24) : 0;
        var left = Math.Max(content.Left, box.Left + (box.Width - textWidth - glyphWidth) / 2);
        if (lead.Length != 0)
        {
            CheckerTheme.Glyph(g, lead, Look == Appearance.Navigation ? CheckerTheme.SymbolNav : CheckerTheme.SymbolButton,
                new Rectangle(left, box.Top, Scale(16), box.Height), accent);
            left += glyphWidth;
        }
        TextRenderer.DrawText(g, caption, Font, new Rectangle(left, box.Top, Math.Max(0, box.Right - left - Scale(6)), box.Height), ink, CheckerTheme.SingleLine);
    }

    /// <summary>Preenchimento, borda, texto e cor do ícone de cada aparência e estado.</summary>
    private (Color Fill, Color Stroke, Color Ink, Color Accent) Colors(bool pressed)
    {
        if (!Enabled)
            return Look == Appearance.Navigation
                ? (CheckerTheme.Navy, CheckerTheme.NavyDivider, CheckerTheme.ColorFor(0x73839A, SystemColors.GrayText), CheckerTheme.ColorFor(0x73839A, SystemColors.GrayText))
                : (CheckerTheme.Disabled, CheckerTheme.DisabledLine, CheckerTheme.DisabledText, CheckerTheme.DisabledText);
        return Look switch
        {
            Appearance.Primary => (pressed ? CheckerTheme.BluePressed : hovered ? CheckerTheme.BlueHover : CheckerTheme.Blue,
                pressed ? CheckerTheme.BluePressed : hovered ? CheckerTheme.BlueHover : CheckerTheme.Blue, Color.White, Color.White),
            Appearance.MaintenanceSolid => (pressed ? CheckerTheme.MaintenanceSolidPressed : hovered ? CheckerTheme.MaintenanceSolidHover : CheckerTheme.MaintenanceSolid,
                pressed ? CheckerTheme.MaintenanceSolidPressed : hovered ? CheckerTheme.MaintenanceSolidHover : CheckerTheme.MaintenanceSolid, Color.White, Color.White),
            Appearance.Navigation => (pressed ? CheckerTheme.NavyPressed : hovered ? CheckerTheme.NavyHover : CheckerTheme.NavyRaised,
                CheckerTheme.NavyLine, CheckerTheme.OnNavy, CheckerTheme.OnNavy),
            Appearance.Warning => (pressed || hovered ? CheckerTheme.WarningHover : CheckerTheme.WarningFill, CheckerTheme.WarningLine,
                CheckerTheme.Warning, CheckerTheme.WarningIcon),
            Appearance.Danger => (pressed ? CheckerTheme.ErrorLine : hovered ? CheckerTheme.ErrorFill : CheckerTheme.Surface, CheckerTheme.ErrorLine,
                CheckerTheme.Error, CheckerTheme.Error),
            Appearance.Maintenance => (pressed ? CheckerTheme.MaintenancePressed : hovered ? CheckerTheme.MaintenanceHover : CheckerTheme.Surface,
                hovered || pressed ? CheckerTheme.MaintenanceLine : CheckerTheme.MaintenanceCardLine, CheckerTheme.Ink, CheckerTheme.MaintenanceStripe),
            _ => (pressed ? CheckerTheme.SurfacePressed : hovered ? CheckerTheme.SurfaceHover : CheckerTheme.Surface,
                hovered || pressed ? CheckerTheme.LineHover : IsCard || IsRow ? CheckerTheme.Line : CheckerTheme.LineButton,
                CheckerTheme.Ink, CheckerTheme.Blue)
        };
    }

    private void PaintListItem(Graphics g, bool pressed)
    {
        // Célula plana: fundo de estado, linhas internas de 1 px (a moldura externa é do ListPanel) e anel de foco interno.
        var fill = !Enabled ? CheckerTheme.Disabled : pressed ? CheckerTheme.SurfacePressed : hovered ? CheckerTheme.SurfaceHover : CheckerTheme.Surface;
        CheckerTheme.Fill(g, ClientRectangle, fill);
        if (Parent is { } list)
        {
            var inner = list.ClientSize.Width - list.Padding.Right;
            var bottom = list.Controls.Cast<Control>().Where(c => c.Visible).Select(c => c.Bottom).DefaultIfEmpty(Bottom).Max();
            if (Right < inner - 1) CheckerTheme.Fill(g, new Rectangle(Width - 1, 0, 1, Height), CheckerTheme.Line);
            if (Bottom < bottom) CheckerTheme.Fill(g, new Rectangle(0, Height - 1, Width, 1), CheckerTheme.Line);
        }
        if (Focused && ShowFocusCues)
            CheckerTheme.StrokeRounded(g, Rectangle.Inflate(ClientRectangle, -Scale(2), -Scale(2)), Scale(4), CheckerTheme.Focus, Scale(2));
        var bounds = Rectangle.Inflate(ClientRectangle, -Scale(14), 0);
        var parts = Text.Split('\n', 2);
        // Nome em até duas linhas (nomes longos de redes não são cortados no meio); host em mono, numa linha própria.
        var titleHeight = Math.Min(Scale(36), WrappedHeight(g, parts[0], CheckerTheme.ListName, bounds.Width));
        var detailHeight = parts.Length == 2 ? TextRenderer.MeasureText(g, parts[1], CheckerTheme.MonoSmall).Height : 0;
        var y = Math.Max(0, (Height - titleHeight - detailHeight - Scale(2)) / 2);
        TextRenderer.DrawText(g, parts[0], CheckerTheme.ListName, new Rectangle(bounds.X, y, bounds.Width, titleHeight),
            Enabled ? CheckerTheme.Ink : CheckerTheme.DisabledText, Wrap);
        if (parts.Length == 2)
            TextRenderer.DrawText(g, parts[1], CheckerTheme.MonoSmall, new Rectangle(bounds.X, y + titleHeight + Scale(2), bounds.Width, detailHeight),
                Enabled ? CheckerTheme.Muted : CheckerTheme.DisabledText, CheckerTheme.SingleLine);
    }

    private void PaintCard(Graphics g, Rectangle bounds, Rectangle box, Color ink, Color accent)
    {
        var large = box.Height >= Scale(76);
        var tileSize = large ? Scale(44) : Math.Min(Scale(36), box.Height - Scale(12));
        var tile = new Rectangle(bounds.Left, box.Top + (box.Height - tileSize) / 2, tileSize, tileSize);
        var maintenance = Look == Appearance.Maintenance;
        CheckerTheme.FillRounded(g, tile, Scale(CheckerTheme.Radius),
            !Enabled ? CheckerTheme.Disabled : maintenance ? CheckerTheme.MaintenanceFill : CheckerTheme.Tint);
        if (StateCode.Length != 0)
            TextRenderer.DrawText(g, StateCode, CheckerTheme.CaptionStrong, tile, accent, CheckerTheme.SingleLine | TextFormatFlags.HorizontalCenter);
        else if (Glyph.Length != 0)
            CheckerTheme.Glyph(g, Glyph, large ? CheckerTheme.SymbolLarge : CheckerTheme.Symbol, tile, accent);
        bounds.X += tileSize + Scale(large ? 16 : 12);
        bounds.Width -= tileSize + Scale(large ? 16 : 12);
        if (bounds.Width < 1) return;
        if (StateCode.Length != 0)
        {
            DrawWrapped(g, Text[(StateCode.Length + 3)..], Font, new Rectangle(bounds.X, box.Top, bounds.Width, box.Height), ink);
            return;
        }
        var parts = Text.Split('\n', 2);
        var titleFont = large ? CheckerTheme.CardLarge : CheckerTheme.Card;
        var titleHeight = Math.Min(Scale(44), WrappedHeight(g, parts[0], titleFont, bounds.Width));
        var subtitleHeight = parts.Length == 2 ? Math.Min(Math.Max(0, box.Height - titleHeight - Scale(8)),
            Math.Min(Scale(32), WrappedHeight(g, parts[1], CheckerTheme.Caption, bounds.Width))) : 0;
        var gap = subtitleHeight != 0 ? Scale(2) : 0;
        var y = box.Top + (box.Height - titleHeight - subtitleHeight - gap) / 2;
        DrawWrapped(g, parts[0], titleFont, new Rectangle(bounds.X, y, bounds.Width, titleHeight), ink);
        if (subtitleHeight != 0)
            DrawWrapped(g, parts[1], CheckerTheme.Caption, new Rectangle(bounds.X, y + titleHeight + gap, bounds.Width, subtitleHeight),
                !Enabled ? CheckerTheme.DisabledText
                : parts[1].StartsWith("Aguardando", StringComparison.Ordinal) ? CheckerTheme.Warning : CheckerTheme.Muted);
    }

    private const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis |
        TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

    private static int WrappedHeight(Graphics g, string text, Font font, int width) =>
        TextRenderer.MeasureText(g, text, font, new Size(Math.Max(1, width), int.MaxValue), Wrap).Height;

    private static void DrawWrapped(Graphics g, string text, Font font, Rectangle bounds, Color color, TextFormatFlags align = TextFormatFlags.Left)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0) return;
        var height = Math.Min(bounds.Height, WrappedHeight(g, text, font, bounds.Width));
        bounds.Y += (bounds.Height - height) / 2;
        bounds.Height = height;
        TextRenderer.DrawText(g, text, font, bounds, color, Wrap | align);
    }

    private int Scale(int value) => CheckerTheme.Scale(value, DeviceDpi);
}

internal sealed class InsetTextBox : TextBox
{
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); ApplyInset(); }
    protected override void OnResize(EventArgs e) { base.OnResize(e); ApplyInset(); }
    protected override void OnDpiChangedAfterParent(EventArgs e) { base.OnDpiChangedAfterParent(e); ApplyInset(); }

    private void ApplyInset()
    {
        var inset = (int)Math.Round(12 * DeviceDpi / 96d);
        if (!IsHandleCreated || !Multiline || ClientSize.Width <= inset * 2 || ClientSize.Height <= inset * 2) return;
        var bounds = new NativeRect(inset, inset - 2, ClientSize.Width - inset, ClientSize.Height - inset + 2);
        const int setFormattingRect = 0x00B3; // EM_SETRECT, using client coordinates.
        SendMessage(Handle, setFormattingRect, IntPtr.Zero, ref bounds);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect(int left, int top, int right, int bottom)
    {
        public int Left = left, Top = top, Right = right, Bottom = bottom;
    }

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr parameter, ref NativeRect rect);
}
