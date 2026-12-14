using System.Diagnostics;
using System.Text;

namespace ComunicacaoChecker;

internal sealed partial class MainForm : Form
{
    internal enum Page { Home, Pdv, Retaguarda, Sefaz, SefazNfe, Pharmacy, Network, Tls, Report, Results, Trace, Ping, ManualPing, Fidelity, FidelityBig, FidelityWeb, Agreement, AgreementBig, AgreementWeb, TrnPortal, TrnWebService }
    private static Color Background => CheckerTheme.Canvas;
    private static Color Ink => CheckerTheme.Ink;
    private static Color Muted => CheckerTheme.Muted;
    private static Color Subtle => CheckerTheme.Subtle;
    private static Color Accent => CheckerTheme.Blue;
    private readonly Store store;
    private readonly Commands commands;
    private readonly Diagnostics diagnostics;
    private readonly IMachine machine;
    private readonly Panel viewport = new BufferedPanel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Background };
    private readonly Button back = MakeButton("←  Voltar", look: CheckerButton.Appearance.Navigation);
    private readonly Button home = MakeButton("Home", look: CheckerButton.Appearance.Navigation);
    private readonly CheckerButton cancel = MakeButton("Cancelar teste", look: CheckerButton.Appearance.Danger);
    private readonly RouteLabel section = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
    private readonly GlyphLabel status = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
    private readonly ActivityBar progress = new() { Anchor = AnchorStyles.Left, Size = new Size(64, 8) };
    private readonly TableLayoutPanel shell = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = Padding.Empty };
    private readonly TableLayoutPanel header = new() { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1, Margin = Padding.Empty };
    private readonly TableLayoutPanel footer = new() { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = Padding.Empty };
    private readonly Label brand = new() { Margin = Padding.Empty, Anchor = AnchorStyles.Left, AutoSize = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly BrandMark mark = new() { Anchor = AnchorStyles.Left, Size = new Size(28, 28) };
    private bool? compactHeader;
    /// <summary>Controles da zona de manutenção (o fundo é pintado atrás deles, no painel de conteúdo).</summary>
    private readonly List<Control> zone = [];
    private readonly Stack<Page> history = new();
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 420 };
    private FlowLayoutPanel content = null!;
    private ListView? steps;
    private ComboBox? attempts;
    private TabControl? reportTabs;
    private Target? selectedTarget;
    private Guid? shownOperation;
    private State state = new([]);
    private string boot = "";
    private bool busy;
    private bool workerRunning;
    private string? activity;
    private CancellationTokenSource? cancellation;
    private Page page;
    private Adapter[]? adapters;
    private string? adapterError;
    private Task? adapterQuery;
    private Guid? selectedAdapter;
    private readonly bool validation;

    public MainForm(Store store, Commands commands, Diagnostics diagnostics, IMachine machine, bool validation = false)
    {
        this.store = store;
        this.commands = commands;
        this.diagnostics = diagnostics;
        this.machine = machine;
        this.validation = validation;
        Text = "Comunicação Checker";
        using var iconStream = typeof(MainForm).Assembly.GetManifestResourceStream("ComunicacaoChecker.AppIcon")!;
        using var embeddedIcon = new Icon(iconStream);
        var appIcon = (Icon)embeddedIcon.Clone();
        Icon = appIcon;
        Disposed += (_, _) => appIcon.Dispose();
        AccessibleName = Text;
        Font = CheckerTheme.Body;
        BackColor = Background;
        ForeColor = Ink;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(480, 350);
        var available = Screen.FromPoint(Cursor.Position).WorkingArea;
        Size = new Size(Math.Min(1024, available.Width), Math.Min(730, available.Height));
        KeyPreview = true;
        KeyDown += (_, e) => { if (e.Alt && e.KeyCode == Keys.Left && back.Enabled) Back(); };
        FormClosing += (_, e) => { if (busy) { e.Cancel = true; cancellation?.Cancel(); } };
        DoubleBuffered = true;
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        shell.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        // App bar: símbolo + nome do produto | caminho da navegação | Voltar e Home (ícone + texto).
        // A barra de título do Windows recebe a mesma cor (CheckerTheme.ApplyTitleBar), formando um único bloco.
        header.BackColor = CheckerTheme.Navy;
        header.ForeColor = CheckerTheme.OnNavy;
        header.Padding = new Padding(16, 0, 16, 0);
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        mark.BackColor = CheckerTheme.Navy;
        // Símbolo da app bar = o próprio ícone do aplicativo.
        var markImage = appIcon.ToBitmap();
        mark.Picture = markImage;
        Disposed += (_, _) => markImage.Dispose();
        mark.AccessibleName = Text;
        mark.Margin = new Padding(0, 0, 10, 0);
        header.Controls.Add(mark, 0, 0);
        brand.Text = Text;
        brand.Font = CheckerTheme.Brand;
        brand.ForeColor = CheckerTheme.OnNavy;
        brand.Margin = new Padding(0, 0, 12, 0);
        header.Controls.Add(brand, 1, 0);
        section.ForeColor = CheckerTheme.OnNavy;
        section.BackColor = CheckerTheme.Navy;
        section.Font = CheckerTheme.HeaderSection;
        section.Margin = Padding.Empty;
        header.Controls.Add(section, 2, 0);
        header.Paint += (_, e) => CheckerTheme.Fill(e.Graphics,
            new Rectangle(0, header.Height - 1, header.Width, 1), CheckerTheme.ColorFor(0x22324A, SystemColors.WindowText));
        back.Anchor = AnchorStyles.Right;
        back.AccessibleName = "Voltar";
        back.Font = CheckerTheme.Body;
        back.Click += (_, _) => Back();
        header.Controls.Add(back, 3, 0);
        home.Anchor = AnchorStyles.Right;
        home.Font = CheckerTheme.Body;
        home.Click += (_, _) => Navigate(Page.Home);
        header.Controls.Add(home, 4, 0);
        // Rodapé: indicador de atividade, status com ícone e "Cancelar teste" quando houver teste cancelável.
        footer.BackColor = CheckerTheme.Surface;
        footer.Padding = new Padding(16, 0, 16, 0);
        footer.Paint += (_, e) => CheckerTheme.Fill(e.Graphics, new Rectangle(0, 0, footer.Width, 1), CheckerTheme.Line);
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        progress.AccessibleName = "Progresso da operação";
        progress.Margin = new Padding(0, 0, 12, 0);
        footer.Controls.Add(progress, 0, 0);
        status.Font = CheckerTheme.Caption;
        status.BackColor = CheckerTheme.Surface;
        status.Padding = Padding.Empty;
        status.Margin = Padding.Empty;
        status.ForeColor = Subtle;
        status.TextChanged += (_, _) => status.ForeColor = status.Text.StartsWith("Erro", StringComparison.OrdinalIgnoreCase)
            ? CheckerTheme.Error : status.Text.Contains("pendente", StringComparison.OrdinalIgnoreCase) ? CheckerTheme.Warning : busy ? Ink : Subtle;
        footer.Controls.Add(status, 1, 0);
        cancel.Anchor = AnchorStyles.Right;
        cancel.Glyph = CheckerTheme.GlyphClose;
        cancel.Font = CheckerTheme.Caption;
        cancel.Click += (_, _) => { cancellation?.Cancel(); status.Text = "Cancelando teste…"; };
        footer.Controls.Add(cancel, 2, 0);
        shell.Controls.Add(header, 0, 0);
        shell.Controls.Add(viewport, 0, 1);
        shell.Controls.Add(footer, 0, 2);
        Controls.Add(shell);
        viewport.Resize += (_, _) => LayoutContent();
        Load += (_, _) => ApplyDensity();
        HandleCreated += (_, _) => CheckerTheme.ApplyTitleBar(this);
        Resize += (_, _) => ApplyDensity();
        timer.Tick += (_, _) => { if (workerRunning) RefreshState(); };
        timer.Start();
        Disposed += (_, _) => timer.Dispose();
        RefreshState();
        Render(Page.Home);
        Shown += async (_, _) =>
        {
            if (this.validation) return;
            try
            {
                boot = await machine.Boot();
                UpdateStatus();
                if (page is Page.Home or Page.Network) Render(page);
                else if (page == Page.Report) UpdateReport();
            }
            catch (Exception ex) { status.Text = ex.Message; }
        };
    }

    internal void Navigate(Page next)
    {
        if (next == Page.Home) history.Clear();
        else if (page != next) history.Push(page);
        Render(next);
    }
    internal void Back() { if (history.TryPop(out var previous)) Render(previous); }
    internal Page CurrentPage => page;

    private void Render(Page next)
    {
        page = next;
        section.Text = next switch
        {
            Page.Home => "Diagnóstico das integrações Linx BIG · PDV e Retaguarda",
            Page.Pdv => "Teste de comunicação – PDV",
            Page.Retaguarda => "Teste de comunicação – Retaguarda",
            Page.Sefaz => "SEFAZ · NFC-e produção · Status Serviço 4.00",
            Page.SefazNfe => "SEFAZ · NF-e produção · Status Serviço 4.00",
            Page.Pharmacy => "Farmácia Popular",
            Page.Fidelity => "PDV · Fidelidade",
            Page.FidelityBig => "Fidelidade · Comunicação com o BIG",
            Page.FidelityWeb => "Fidelidade · WEB Estabelecimento",
            Page.Agreement => "PDV · Convênio",
            Page.AgreementBig => "Convênio · Comunicação com o BIG",
            Page.AgreementWeb => "Convênio · WEB Estabelecimento",
            Page.TrnPortal => Catalog.TrnPortalName,
            Page.TrnWebService => "TRN CENTRE · Web service",
            Page.Network => "Limpeza de rede – Máquina",
            Page.Tls => "Configurar TLS/SSL · Schannel Client",
            Page.Report => "Relatório da operação",
            Page.Trace => "Limpeza de rede · Tracert",
            Page.Ping => "Limpeza de rede · Teste de ping",
            Page.ManualPing => "Teste de ping · Endereço manual",
            _ => "Resultados e histórico"
        };
        back.Visible = next != Page.Home;
        back.Enabled = history.Count != 0;
        home.Visible = next != Page.Home;
        section.AccessibleName = "Seção atual: " + section.Text;
        brand.Visible = compactHeader != true || next == Page.Home;
        UpdateRoute();
        zone.Clear();
        viewport.SuspendLayout();
        foreach (Control old in viewport.Controls.Cast<Control>().ToArray()) old.Dispose();
        viewport.AutoScrollPosition = System.Drawing.Point.Empty;
        var compact = IsCompact;
        content = new BufferedFlowPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty,
            Padding = new Padding(0, Px(compact ? 8 : 20), 0, Px(compact ? 12 : 28)) };
        content.Location = new System.Drawing.Point(0, 0);
        content.Paint += PaintZone;
        content.SuspendLayout();
        viewport.Controls.Add(content);
        steps = null;
        attempts = null;
        reportTabs = null;
        reportHeading = null;
        stepDetails = null;
        switch (next)
        {
            case Page.Home: BuildHome(); break;
            case Page.Pdv: BuildPdv(); break;
            case Page.Retaguarda: BuildRetaguarda(); break;
            case Page.Sefaz: BuildTargets("Selecione a UF", c => c.Sefaz, 3); break;
            case Page.SefazNfe: BuildTargets("Selecione a UF", c => c.SefazNfe, 3); break;
            case Page.Pharmacy: BuildTargets("Selecione o ambiente", c => c.FarmaciaPopular, 2); break;
            case Page.Fidelity: BuildPartnerMenu(Page.FidelityBig, Page.FidelityWeb); break;
            case Page.FidelityBig: BuildPartnerTargets(PartnerCatalog.Fidelity, web: false); break;
            case Page.FidelityWeb: BuildPartnerTargets(PartnerCatalog.Fidelity, web: true); break;
            case Page.Agreement: BuildPartnerMenu(Page.AgreementBig, Page.AgreementWeb); break;
            case Page.AgreementBig: BuildPartnerTargets(PartnerCatalog.Agreement, web: false); break;
            case Page.AgreementWeb: BuildPartnerTargets(PartnerCatalog.Agreement, web: true); break;
            case Page.TrnPortal: BuildTrnPortal(); break;
            case Page.TrnWebService: Notice("Aguardando a URL da API para habilitar o teste."); break;
            case Page.Network: BuildNetwork(); break;
            case Page.Tls: BuildTls(); break;
            case Page.Report: BuildReport(); break;
            case Page.Results: BuildResults(); break;
            case Page.Trace: BuildTrace(); break;
            case Page.Ping: BuildPing(); break;
            case Page.ManualPing: BuildManualPing(); break;
        }
        content.ResumeLayout(false);
        LayoutContent();
        viewport.ResumeLayout(true);
        UpdateStatus();
    }

    /// <summary>Nome curto de cada tela no caminho da app bar (a tela inicial não aparece no caminho).</summary>
    private static string Crumb(Page value) => value switch
    {
        Page.Pdv => "PDV",
        Page.Retaguarda => "Retaguarda",
        Page.Sefaz => "SEFAZ · NFC-e",
        Page.SefazNfe => "SEFAZ · NF-e",
        Page.Pharmacy => "Farmácia Popular",
        Page.Fidelity => "Fidelidade",
        Page.Agreement => "Convênio",
        Page.FidelityBig or Page.AgreementBig => "Comunicação com o BIG",
        Page.FidelityWeb or Page.AgreementWeb => "WEB Estabelecimento",
        Page.TrnPortal => "Portal TRN CENTRE",
        Page.TrnWebService => "Web service",
        Page.Network => "Limpeza de rede – Máquina",
        Page.Tls => "Configurar TLS/SSL",
        Page.Report => "Relatório da operação",
        Page.Trace => "Tracert",
        Page.Ping => "Teste de ping",
        Page.ManualPing => "Endereço manual",
        Page.Results => "Resultados e histórico",
        _ => ""
    };

    /// <summary>
    /// Caminho montado a partir do histórico de navegação que já existe. A seção atual usa o título completo
    /// (ex.: "SEFAZ · NFC-e produção · Status Serviço 4.00"), sem repetir o nome da tela anterior.
    /// </summary>
    private void UpdateRoute()
    {
        var past = new List<string>();
        foreach (var item in history.Reverse())
        {
            var name = Crumb(item);
            if (name.Length != 0 && (past.Count == 0 || past[^1] != name)) past.Add(name);
        }
        var current = page == Page.Home ? "" : section.Text;
        if (past.Count > 0)
        {
            var cut = current.IndexOf(" · ", StringComparison.Ordinal);
            if (cut > 0 && past[^1].StartsWith(current[..cut], StringComparison.Ordinal)) current = current[(cut + 3)..];
        }
        section.SetRoute(past.ToArray(), current, compactHeader == true, brand.Visible && (past.Count > 0 || current.Length > 0));
    }

    /// <summary>Ajusta app bar e rodapé à largura e à altura da janela (480 × 350 até tela cheia, em qualquer DPI).</summary>
    private void ApplyDensity()
    {
        if (ClientSize.Width == 0) return;
        var narrow = ClientSize.Width < Px(CheckerTheme.CompactWidth);
        var low = ClientSize.Height < Px(480);
        SetHeight(shell.RowStyles[0], Px(narrow || low ? 44 : 52));
        SetHeight(shell.RowStyles[2], Px(narrow || low ? 32 : 36));
        var sidePadding = Px(narrow ? 12 : 16);
        var barPadding = new Padding(sidePadding, 0, sidePadding, 0);
        if (header.Padding != barPadding) header.Padding = barPadding;
        if (footer.Padding != barPadding) footer.Padding = barPadding;
        if (compactHeader == narrow && mark.Width == Px(narrow ? 24 : 28)) return;
        compactHeader = narrow;
        header.SuspendLayout();
        mark.Size = new Size(Px(narrow ? 24 : 28), Px(narrow ? 24 : 28));
        mark.Margin = new Padding(0, 0, Px(10), 0);
        // Estreito: o nome do produto e as telas anteriores saem; a seção atual pode ocupar duas linhas, sem reticências.
        // Na tela inicial (sem caminho), o nome do produto fica sempre visível.
        brand.Visible = !narrow || page == Page.Home;
        brand.Margin = new Padding(0, 0, Px(12), 0);
        foreach (var button in new[] { back, home })
        {
            button.Padding = new Padding(Px(narrow ? 10 : 12), 0, Px(narrow ? 10 : 12), 0);
            button.MinimumSize = new Size(0, Px((narrow ? 30 : 32) + CheckerTheme.FocusInset * 2));
            button.Margin = new Padding(Px(narrow ? 2 : 4), 0, 0, 0);
        }
        cancel.Padding = new Padding(Px(10), 0, Px(10), 0);
        cancel.MinimumSize = new Size(0, Px(26 + CheckerTheme.FocusInset * 2));
        cancel.Margin = new Padding(Px(8), 0, 0, 0);
        progress.Size = new Size(Px(64), Px(8));
        progress.Margin = new Padding(0, 0, Px(12), 0);
        header.ResumeLayout(true);
        UpdateRoute();
        static void SetHeight(RowStyle style, int value) { if (Math.Abs(style.Height - value) >= 1) style.Height = value; }
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        compactHeader = null;
        ApplyDensity();
        // Recria a tela atual com as medidas do novo DPI (o conteúdo é montado em px do monitor atual).
        if (OwnedForms.Length == 0 && !IsDisposed) Render(page);
    }

    private int Px(int value) => (int)Math.Round(value * DeviceDpi / 96d);
    private bool IsCompact => viewport.ClientSize.Width > 0 && viewport.ClientSize.Width < Px(CheckerTheme.CompactWidth);
    private int GridGap => Px(CheckerTheme.Gap - CheckerTheme.FocusInset * 2);

    private void LayoutContent()
    {
        if (content is null || content.IsDisposed) return;
        var compact = IsCompact;
        var gutter = Px(compact ? CheckerTheme.GutterCompact : CheckerTheme.Gutter);
        var available = viewport.ClientSize.Width - gutter * 2 - SystemInformation.VerticalScrollBarWidth;
        var width = Math.Clamp(available, Px(220), Px(CheckerTheme.MaxContentWidth));
        var zoneLeft = Px(compact ? 14 : 20);
        var zoneRight = Px(compact ? 10 : 16);
        content.SuspendLayout();
        content.Left = Math.Max(0, (available - width) / 2) + viewport.AutoScrollPosition.X;
        foreach (Control child in content.Controls)
        {
            // Zona de manutenção: conteúdo recuado (faixa de 4 px + respiro) dentro do fundo pintado.
            var inZone = zone.Contains(child);
            var left = inZone ? gutter + zoneLeft : gutter;
            var childWidth = inZone ? width - zoneLeft - zoneRight : width;
            if (child.Margin.Left != left) child.Margin = new Padding(left, child.Margin.Top, 0, child.Margin.Bottom);
            child.Width = childWidth;
            if (child is Label label) label.MaximumSize = new Size(childWidth, 0);
            if (child is FieldHost) child.Height = Px(CheckerTheme.ControlHeight + 2);
            if (child is not FlowLayoutPanel grid) continue;
            grid.MaximumSize = new Size(childWidth, 0);
            if (grid.Tag is not int max) continue;
            if (grid is ListPanel)
            {
                // Lista: células encostadas (as linhas de 1 px separam), dentro da moldura do painel.
                grid.MinimumSize = grid.MaximumSize = new Size(childWidth, 0);
                var cells = Math.Clamp(childWidth / Px(280), 1, max);
                var cellWidth = (childWidth - grid.Padding.Horizontal) / cells;
                foreach (Control cell in grid.Controls) if (cell.Width != cellWidth) cell.Width = cellWidth;
                continue;
            }
            // A margem direita do último cartão fica fora da área visível: bordas alinhadas com campos e linhas.
            var gap = GridGap;
            grid.MinimumSize = grid.MaximumSize = new Size(childWidth + gap, 0);
            grid.Width = childWidth + gap;
            var first = grid.Controls.OfType<CheckerButton>().FirstOrDefault();
            var columns = Math.Clamp(childWidth / Px(first?.IsCard == true ? 226 : 186), 1, max);
            var tileWidth = (childWidth + gap) / columns - gap;
            foreach (Control tile in grid.Controls) if (tile.Width != tileWidth) tile.Width = tileWidth;
        }
        if (reportTabs is not null && reportHeading is not null)
            reportHeading.Visible = viewport.ClientSize.Height >= Px(400);
        content.ResumeLayout(true);
        if (zone.Count != 0) content.Invalidate();
        // A aba ativa do relatório ocupa a altura disponível; o início do resumo aparece já na primeira vista.
        if (reportTabs is not null) reportTabs.Height = Math.Max(Px(110),
            viewport.ClientSize.Height - reportTabs.Top - content.Padding.Bottom - reportTabs.Margin.Bottom - Px(2));
    }

    /// <summary>Fundo da zona de manutenção: cor própria, borda de 1 px e faixa lateral cobre de 4 px.</summary>
    private void PaintZone(object? sender, PaintEventArgs e)
    {
        if (zone.Count == 0 || SystemInformation.HighContrast) return;
        var members = zone.Where(c => !c.IsDisposed && c.Parent == content && c.Visible).ToArray();
        if (members.Length == 0) return;
        var compact = IsCompact;
        var gutter = Px(compact ? CheckerTheme.GutterCompact : CheckerTheme.Gutter);
        var left = gutter + Px(CheckerTheme.FocusInset);
        var right = members.Max(c => c is FlowLayoutPanel { Tag: int } g ? g.Right - GridGap : c.Right) + Px(compact ? 10 : 16) - Px(CheckerTheme.FocusInset);
        var top = members.Min(c => c.Top) - Px(14);
        var bottom = members.Max(c => c.Bottom) + Px(12);
        var rect = new Rectangle(left, top, right - left, bottom - top);
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var radius = Px(CheckerTheme.Radius);
        CheckerTheme.FillRounded(g, rect, radius, CheckerTheme.MaintenanceZone);
        CheckerTheme.StrokeRounded(g, rect, radius, CheckerTheme.MaintenanceZoneLine);
        using var clip = CheckerTheme.Rounded(rect, radius);
        g.SetClip(clip);
        CheckerTheme.Fill(g, new Rectangle(rect.Left, rect.Top, Px(4), rect.Height), CheckerTheme.MaintenanceStripe);
        g.ResetClip();
    }

    /// <summary>Coloca os controles indicados na zona de manutenção (fundo próprio, recuo e respiro). Ordem e textos não mudam.</summary>
    private void MaintenanceZone(params Control[] members)
    {
        if (SystemInformation.HighContrast || members.Length == 0) return;
        foreach (var member in members)
        {
            zone.Add(member);
            member.BackColor = CheckerTheme.MaintenanceZone;
            if (member is CheckerButton button) button.Backdrop = CheckerTheme.MaintenanceZone;
            foreach (var child in member.Controls.OfType<CheckerButton>()) child.Backdrop = CheckerTheme.MaintenanceZone;
        }
        members[0].Margin = new Padding(members[0].Margin.Left, Px(34), 0, members[0].Margin.Bottom);
        members[^1].Margin = new Padding(members[^1].Margin.Left, members[^1].Margin.Top, 0, Px(16));
    }

    private void Add(Control control)
    {
        control.Margin = new Padding(Px(IsCompact ? CheckerTheme.GutterCompact : CheckerTheme.Gutter), Px(4), 0, Px(4));
        content.Controls.Add(control);
    }
    private Label Heading(string value, bool display = false)
    {
        var compact = IsCompact;
        var font = display ? compact ? CheckerTheme.DisplayCompact : CheckerTheme.Display : compact ? CheckerTheme.HeadingCompact : CheckerTheme.Heading;
        var label = new Label { Text = value, AutoSize = true, Font = font, ForeColor = Ink };
        Add(label);
        label.Margin = new Padding(label.Margin.Left, Px(2), 0, Px(display ? 0 : 6));
        return label;
    }
    /// <summary>Linha de apoio sob o título (ex.: descrição da tela inicial).</summary>
    private Label Lede(string value)
    {
        var label = new Label { Text = value, AutoSize = true, Font = IsCompact ? CheckerTheme.Caption : CheckerTheme.Body, ForeColor = Muted };
        Add(label);
        label.Margin = new Padding(label.Margin.Left, 0, 0, Px(12));
        return label;
    }
    /// <summary>Rótulo pequeno acima do título (ex.: "Operação").</summary>
    private Label Eyebrow(string value)
    {
        var label = new Label { Text = value, AutoSize = true, Font = CheckerTheme.Caption, ForeColor = Subtle };
        Add(label);
        label.Margin = new Padding(label.Margin.Left, Px(2), 0, 0);
        return label;
    }
    private Label Subheading(string value, string glyph = "", string badge = "", string badgeGlyph = "", bool maintenance = false)
    {
        Label label = glyph.Length == 0 && badge.Length == 0
            ? new Label { Text = value, AutoSize = true, Font = CheckerTheme.Section, ForeColor = Ink }
            : new SectionLabel { Text = value, Font = CheckerTheme.Section, ForeColor = maintenance ? CheckerTheme.Maintenance : Ink,
                Glyph = glyph, GlyphColor = maintenance ? CheckerTheme.MaintenanceStripe : Ink,
                Badge = badge, BadgeGlyph = badgeGlyph, BadgeMaintenance = maintenance };
        Add(label);
        if (content.Controls.Count > 1) label.Margin = new Padding(label.Margin.Left, Px(CheckerTheme.SectionGap), 0, Px(4));
        return label;
    }
    private Label Note(string value)
    {
        var label = new Label { Text = value, AutoSize = true, ForeColor = Subtle, Font = CheckerTheme.Caption };
        Add(label);
        return label;
    }
    private void Notice(string value, bool error = false) => Add(new NoticeLabel
    {
        Text = value, AutoSize = true, IsError = error, ForeColor = error ? CheckerTheme.Error : CheckerTheme.Warning,
        BackColor = error ? CheckerTheme.ErrorFill : CheckerTheme.WarningFill, Padding = new Padding(Px(42), Px(10), Px(14), Px(10))
    });
    private FlowLayoutPanel Toolbar(params Control[] buttons)
    {
        var row = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        row.Controls.AddRange(buttons);
        Add(row);
        row.Margin = new Padding(row.Margin.Left, Px(2), 0, Px(2));
        return row;
    }
    private CheckerButton ButtonRow(string label, Action click, bool primary = false, CheckerButton.Appearance look = CheckerButton.Appearance.Secondary,
        string glyph = "")
    {
        var button = ActionButton(label, click, primary, look, glyph);
        button.AutoSize = false;
        button.IsRow = true;
        button.Height = Px(44 + CheckerTheme.FocusInset * 2);
        button.TextAlign = ContentAlignment.MiddleLeft;
        Add(button);
        button.Margin = new Padding(button.Margin.Left, Px(1), 0, Px(1));
        return button;
    }
    private static CheckerButton MakeButton(string label, bool primary = false, CheckerButton.Appearance look = CheckerButton.Appearance.Secondary)
    {
        var button = new CheckerButton { Text = label, AccessibleName = label, AutoSize = true,
            Look = primary ? CheckerButton.Appearance.Primary : look,
            Margin = new Padding(0, 0, CheckerTheme.Gap - CheckerTheme.FocusInset * 2, 0), Padding = new Padding(14, 0, 14, 0),
            MinimumSize = new Size(0, CheckerTheme.ControlHeight + CheckerTheme.FocusInset * 2),
            TextAlign = ContentAlignment.MiddleCenter, FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false,
            BackColor = primary ? Accent : CheckerTheme.Surface,
            ForeColor = primary ? CheckerTheme.ColorFor(0xFFFFFF, SystemColors.HighlightText) : Ink, Cursor = Cursors.Hand };
        button.FlatAppearance.BorderColor = primary ? Accent : CheckerTheme.Line;
        return button;
    }
    /// <summary>Botão criado depois da escala automática do formulário: margens e altura em px do DPI atual.</summary>
    private CheckerButton NewButton(string label, bool primary = false, CheckerButton.Appearance look = CheckerButton.Appearance.Secondary,
        string glyph = "")
    {
        var button = MakeButton(label, primary, look);
        button.Glyph = glyph;
        button.Font = primary || look == CheckerButton.Appearance.MaintenanceSolid ? CheckerTheme.Strong : CheckerTheme.Body;
        button.Margin = new Padding(0, 0, GridGap, 0);
        button.Padding = new Padding(Px(14), 0, Px(14), 0);
        button.MinimumSize = new Size(0, Px(CheckerTheme.ControlHeight + CheckerTheme.FocusInset * 2));
        return button;
    }
    private CheckerButton ActionButton(string label, Action click, bool primary = false, CheckerButton.Appearance look = CheckerButton.Appearance.Secondary,
        string glyph = "")
    {
        var button = NewButton(label, primary, look, glyph);
        button.Click += (_, _) => click();
        return button;
    }
    private FlowLayoutPanel Grid(int maxColumns, IEnumerable<(string Text, Action Click)> choices, int height,
        CheckerButton.Appearance look = CheckerButton.Appearance.Secondary, bool list = false)
    {
        FlowLayoutPanel grid = list ? new ListPanel() : new BufferedFlowPanel();
        grid.Tag = maxColumns;
        grid.AutoSize = true;
        grid.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        grid.SuspendLayout();
        foreach (var (text, click) in choices)
        {
            var card = ActionButton(text, click, look: look);
            card.AutoSize = false;
            card.MinimumSize = Size.Empty;
            // Altura visível = altura pedida; a margem de foco (2 px de cada lado) fica por fora.
            card.Height = list ? Px(height) : Px(height + CheckerTheme.FocusInset * 2);
            card.TextAlign = ContentAlignment.MiddleLeft;
            card.Margin = list ? Padding.Empty : new Padding(0, 0, GridGap, GridGap);
            card.Padding = Padding.Empty;
            card.IsListItem = list;
            card.IsCard = !list && height >= 44;
            if (text.Length > 5 && text.AsSpan(2, 3).SequenceEqual(" — ") && Catalog.Ufs.Contains(text[..2]))
                card.StateCode = text[..2];
            else if (card.IsCard) card.Glyph = look == CheckerButton.Appearance.Maintenance ? CheckerTheme.GlyphShield : CardGlyph(text);
            grid.Controls.Add(card);
        }
        grid.ResumeLayout(false);
        Add(grid);
        if (!list) grid.Margin = new Padding(grid.Margin.Left, Px(2), 0, 0);
        return grid;
    }
    /// <summary>Marca com seta de avanço os cartões que abrem outra tela (os demais executam o teste direto).</summary>
    private static void Opens(FlowLayoutPanel grid, params string[] titles)
    {
        foreach (var card in grid.Controls.OfType<CheckerButton>())
            if (titles.Length == 0 || titles.Contains(card.Text.Split('\n', 2)[0])) card.Opens = true;
    }
    /// <summary>Campo de texto com moldura própria (borda visível, foco e ícone de busca opcional).</summary>
    private TextBox Field(TextBox input, bool search)
    {
        input.Font = CheckerTheme.Body;
        input.ForeColor = Ink;
        var host = new FieldHost(input, search) { Height = Px(CheckerTheme.ControlHeight + 2) };
        Add(host);
        return input;
    }
    /// <summary>Ícone por categoria, nunca por marca (ver design/direcao-visual.md, seção 6).</summary>
    private static string CardGlyph(string text) => text.Split('\n', 2)[0] switch
    {
        "PDV" => "",
        "Retaguarda" => "",
        "Limpeza de rede – Máquina" => "",
        "Gerar relatório da operação" or "Relatorios BIG" => "",
        "TEF" or "Conciliação de cartão (Equals)" => "",
        "QR Linx" => "",
        "iFood" or "Farmacias APP" => "",
        "Recarga RV" => "",
        "Funcional Card" or "Epharma" => "",
        "Licença Sistema BIG" => "",
        "DermaClub" or "FIDELIDADE" => "",
        "Convênio" => "",
        "SEFAZ - NFC-e" or "SEFAZ - NF-e" or "Envio de SNGPC" => "",
        "PlugPharma" => "",
        "WEB Estabelecimento" or Catalog.TrnPortalName or "Web service" or "Testar DNS público" => "",
        "Verificar firewall" => "",
        "Teste de ping" or "Internet local" => "",
        "Tracert" => "",
        "Endereço manual" => "",
        _ when text.StartsWith("Farmácia Popular", StringComparison.Ordinal) => "",
        _ => ""
    };
    private void BuildHome()
    {
        Heading("O que você precisa fazer?", display: true);
        Lede(section.Text);
        var main = Grid(2,
        [
            ("PDV\nTeste as integrações do caixa", () => Navigate(Page.Pdv)),
            ("Retaguarda\nTeste as integrações da retaguarda", () => Navigate(Page.Retaguarda)),
            ("Limpeza de rede – Máquina\nConsulte e ajuste a configuração", () => Navigate(Page.Network)),
            ("Gerar relatório da operação\nRevise e exporte o histórico", () => Navigate(Page.Report))
        ], 84);
        Opens(main);
        // Atalhos de atendimento (reteste, pendências e histórico) ficam agrupados sob um título próprio.
        var before = content.Controls.Count;
        AddFollowups();
        if (state.Operations.Count > 0) ButtonRow("Ver resultados anteriores", () => Navigate(Page.Results), glyph: CheckerTheme.GlyphHistory).Opens = true;
        if (content.Controls.Count > before)
        {
            Subheading("Atividade recente");
            content.Controls.SetChildIndex(content.Controls[^1], before);
        }
    }
    private void BuildPdv()
    {
        Heading("Escolha uma integração");
        var catalog = LoadCatalog();
        if (catalog is null) return;
        var targets = catalog.Integracoes.Select(t => (t.Nome + (!t.Configured ? "\nAguardando configuração" : ""),
            (Action)(() => BeginTest(t.Id)))).ToList();
        // Todos os cartões juntos numa única grade, na ordem de sempre; os que abrem uma seleção levam a seta.
        targets.Add(("SEFAZ - NFC-e\nSelecione a UF", () => Navigate(Page.Sefaz)));
        targets.Add(("Farmácia Popular\nProdução e homologação", () => Navigate(Page.Pharmacy)));
        targets.Add(("FIDELIDADE\nAutorizadores e páginas de cadastro", () => Navigate(Page.Fidelity)));
        targets.Add(("Convênio\nAutorizadores e páginas de cadastro", () => Navigate(Page.Agreement)));
        targets.Add((Catalog.TrnPortalName, () => Navigate(Page.TrnPortal)));
        var grid = Grid(3, targets, 64);
        Opens(grid, "SEFAZ - NFC-e", "Farmácia Popular", "FIDELIDADE", "Convênio", Catalog.TrnPortalName);
        Note("Cada teste verifica separadamente DNS, TCP e HTTPS quando cadastrado. Os cartões com seta abrem uma seleção.");
    }
    private void BuildTrnPortal()
    {
        Heading("Escolha o teste");
        var grid = Grid(2,
        [
            ("Web service\nAguardando a URL da API", () => Navigate(Page.TrnWebService)),
            ("TRN Centre na máquina\nTeste a conexão com os servidores", () =>
                BeginTests(Catalog.TrnTerminals.Select(target => target.Id).ToArray()))
        ], 76);
        Opens(grid, "Web service");
    }
    private void BuildTargets(string title, Func<Catalog, Target[]> select, int columns)
    {
        Heading(title);
        var catalog = LoadCatalog();
        if (catalog is not null)
            Grid(columns, select(catalog).Select(t => (t.Uf is null ? t.Nome : $"{t.Uf} — {t.Nome}",
                (Action)(() => BeginTest(t.Id)))), page == Page.Pharmacy ? 64 : 48);
    }
    private void BuildRetaguarda()
    {
        Heading("Escolha uma integração");
        var catalog = LoadCatalog();
        if (catalog is null) return;
        var grid = Grid(3,
        [
            ("DOME", () => BeginTests(catalog.RetaguardaFor("dome").Select(t => t.Id).ToArray())),
            ("iMendes", () => BeginTests(catalog.RetaguardaFor("imendes").Select(t => t.Id).ToArray())),
            ("SEFAZ - NF-e\nSelecione a UF", () => Navigate(Page.SefazNfe)),
            ("Conciliação de cartão (Equals)", () => BeginTest("equals")),
            ("Envio de SNGPC", () => BeginTest("sngpc")),
            ("Relatorios BIG", () => BeginTest("relatorios-big")),
            ("PlugPharma", () => BeginTest("plugpharma"))
        ], 64);
        Opens(grid, "SEFAZ - NF-e");
        Note("Cada botão testa os endereços da integração. Consulte o resultado de cada rota no histórico.");
    }
    private Catalog? LoadCatalog()
    {
        try { return Catalog.Load(Program.CatalogPath); }
        catch (Exception ex)
        {
            Subheading("Não foi possível ler o cadastro de integrações");
            Notice($"Erro no cadastro: {ex.Message}", error: true);
            Note("Corrija o arquivo integracoes.json ao lado do executável e use Recarregar cadastro.");
            ButtonRow("Recarregar cadastro", () => Render(page), true, glyph: CheckerTheme.GlyphRefresh);
            return null;
        }
    }

    private void BeginTest(string id, bool repeat = false, Guid? previousId = null) => BeginTests([id], repeat, previousId);

    private async void BeginTests(string[] ids, bool repeat = false, Guid? previousId = null)
    {
        if (busy) return;
        try
        {
            var catalog = Catalog.Load(Program.CatalogPath);
            var targets = ids.Select(id => catalog.All.Single(t => t.Id == id)).ToArray();
            using var source = new CancellationTokenSource();
            cancellation = source;
            try
            {
                for (var i = 0; i < targets.Length && !source.IsCancellationRequested; i++)
                {
                    var target = targets[i];
                    selectedTarget = target;
                    var previous = repeat ? previousId ?? state.Operations.LastOrDefault(o => o.TargetId == target.Id && o.Steps.Count > 0)?.Id : null;
                    var item = StartOperation(target.Label, target.Id, previous);
                    StepAdd(item, new("Destino", "Selecionado", target.Configured && target.Host is { } host && Target.ValidHost(host)
                        ? $"{host} · porta {target.Porta}" : target.Label));
                    SetBusy(true, targets.Length == 1 ? $"Testando {target.Label}…" : $"Testando {target.Label} ({i + 1}/{targets.Length})…");
                    if (i == 0) Navigate(Page.Results);
                    await Diagnose(target, item, source.Token);
                }
            }
            finally { cancellation = null; SetBusy(false); }
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async Task Diagnose(Target target, Operation item, CancellationToken token)
    {
        try { await Task.Run(() => diagnostics.Test(target, step => Invoke(() => StepAdd(item, step)), token), token); }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) { StepAdd(item, new("Diagnóstico", "Falha", ex.Message)); }
        if (token.IsCancellationRequested && item.Steps.All(s => s.Status != "Cancelado"))
            StepAdd(item, new("Diagnóstico", "Cancelado", "Teste interrompido pelo usuário."));
    }

    private Operation StartOperation(string title, string? target = null, Guid? previous = null)
    {
        var item = new Operation(Guid.NewGuid(), DateTimeOffset.Now, title, target, previous, []);
        state.Operations.Add(item);
        try { store.Save(state); }
        catch { state.Operations.Remove(item); throw; }
        shownOperation = item.Id;
        return item;
    }
    private void StepAdd(Operation item, Step step)
    {
        item.Steps.Add(step);
        store.Save(state);
        if (page == Page.Results) FillResults();
        else if (page == Page.Report) UpdateReport();
    }
    private void RefreshState()
    {
        try
        {
            // An elevated worker is the only writer while a machine action runs.
            var previousLast = state.Operations.LastOrDefault()?.Id;
            state = store.Read();
            if (workerRunning && state.Operations.LastOrDefault() is { } last && last.Id != previousLast)
                shownOperation = last.Id;
            if (page == Page.Results) FillResults();
            if (page == Page.Report) UpdateReport();
            UpdateStatus();
        }
        catch (Exception ex) { status.Text = "Erro ao ler histórico: " + ex.Message; }
    }
    private void SetBusy(bool value, string? text = null)
    {
        busy = value;
        activity = text;
        UpdateStatus();
    }
    private void UpdateStatus()
    {
        progress.Visible = busy;
        status.Glyph = busy ? "" : CheckerTheme.GlyphHistory;
        cancel.Visible = cancellation is not null;
        if (busy) { status.Text = activity ?? "Operação em andamento…"; return; }
        status.Text = state.NeedsRestart(boot) ? "Reinicialização do Windows pendente" :
            state.Pending is not null ? "Aplicação de DNS pendente" :
            $"{state.Operations.Count} operação(ões) no histórico · {Environment.MachineName}";
    }
    private void ShowError(string value) => MessageBox.Show(this, value, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
    /// <summary>Confirmação no padrão do aplicativo, com rótulos em português e foco inicial em "Não".</summary>
    private bool Confirm(string value) => AskDialog("Confirme a ação", value, "Sim", "Não");
}
