namespace ComunicacaoChecker;

internal sealed partial class MainForm
{
    private Label? reportMetadata;
    private Label? reportHeading;
    private RichTextBox? reportSummary;
    private RichTextBox? reportDetails;
    private (int Count, Guid? LastId, int Steps, bool Restart, bool Dns)? reportVersion;
    private bool reportDetailsDirty;

    private void BuildReport()
    {
        // Título só quando há altura; ações e metadados numa única faixa, para o texto do resumo aparecer já na primeira vista.
        reportHeading = Heading("Relatório da operação");
        reportMetadata = new Label { AutoSize = true, ForeColor = Muted, Font = CheckerTheme.Caption,
            Margin = new Padding(Px(4), Px(11), 0, 0) };
        Toolbar(ActionButton("Exportar TXT…", Export, true, glyph: CheckerTheme.GlyphSave),
            ActionButton("Copiar resumo", CopyReportSummary, glyph: CheckerTheme.GlyphCopy), reportMetadata);

        reportTabs = ReportTabControl();
        reportSummary = AddReportTab("Resumo");
        reportDetails = AddReportTab("Detalhes técnicos");
        Add(reportTabs);
        reportVersion = null;
        reportTabs.SelectedIndexChanged += (_, _) => UpdateReport();
        UpdateReport();

        RichTextBox AddReportTab(string title)
        {
            var tab = new TabPage(title) { Padding = new Padding(Px(16), Px(12), Px(16), Px(12)), BackColor = CheckerTheme.Surface };
            var text = new RichTextBox { Dock = DockStyle.Fill, BackColor = CheckerTheme.Surface, ForeColor = Ink, BorderStyle = BorderStyle.None,
                DetectUrls = false, ReadOnly = true, ScrollBars = RichTextBoxScrollBars.Vertical, AccessibleName = title };
            tab.Controls.Add(text);
            reportTabs.TabPages.Add(tab);
            return text;
        }
    }

    private void CopyReportSummary()
    {
        try
        {
            Clipboard.SetText(Report.Summary(state, boot));
            status.Text = "Resumo copiado para o chamado.";
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void UpdateReport()
    {
        if (reportTabs is null || reportMetadata is null || reportSummary is null || reportDetails is null) return;
        var last = state.Operations.LastOrDefault();
        var version = (state.Operations.Count, last?.Id, last?.Steps.Count ?? 0, state.NeedsRestart(boot), state.Pending is not null);
        if (reportVersion != version)
        {
            reportVersion = version;
            var count = state.Operations.Count;
            reportMetadata.Text = $"{Environment.MachineName}  ·  {count} {(count == 1 ? "operação registrada" : "operações registradas")}";
            RenderReportSection(reportSummary, Report.Recent(state), technical: false);
            reportDetailsDirty = true;
        }
        if (reportTabs.SelectedIndex == 1 && reportDetailsDirty)
        {
            RenderReportSection(reportDetails, state.Operations.AsEnumerable().Reverse(), technical: true);
            reportDetailsDirty = false;
        }
    }

    private void RenderReportSection(RichTextBox box, IEnumerable<Operation> operations, bool technical)
    {
        var title = CheckerTheme.Section;
        var strong = CheckerTheme.Section;
        var technicalFont = CheckerTheme.Mono;
        box.Clear();
        if (!technical)
        {
            AddText("Resumo para o chamado\n", Accent, title);
            AddText(Report.Pending(state, boot) + "\n\n", Muted);
        }
        if (state.Operations.Count == 0) AddText("Nenhuma operação registrada.\n", Muted);
        foreach (var operation in operations)
        {
            AddText(operation.Title + "\n", Ink, title);
            AddText($"{operation.Time:dd/MM/yyyy HH:mm:ss}\n", Muted);
            foreach (var step in operation.Steps)
            {
                AddText(step.Name + "  ·  ", Ink, strong);
                AddText(" " + CheckerTheme.GlyphFor(step), StepColor(step), CheckerTheme.SymbolSmall, StepBackground(step));
                AddText(" " + step.Status + " ", StepColor(step), strong, StepBackground(step));
                AddText("\n", Ink);
                AddText((technical ? step.Summary : Report.FirstLine(step)) + "\n", Ink);
                if (technical && !string.IsNullOrWhiteSpace(step.Details) && step.Details.Trim() != step.Summary.Trim())
                    AddText(step.Details.TrimEnd() + "\n", Muted, technicalFont);
                if (technical) AddText("\n", Ink);
            }
            if (technical && state.Operations.Find(candidate => candidate.Id == operation.Previous) is { } previous)
            {
                AddText($"Antes e depois · teste anterior em {previous.Time:dd/MM HH:mm}\n", Accent, strong);
                foreach (var (before, after) in Report.Changes(previous, operation))
                {
                    AddText(after.Name + "\n", Ink, strong);
                    AddText($"Antes · {before.Status} — {before.Summary}\n", StepColor(before));
                    AddText($"Depois · {after.Status} — {after.Summary}\n", StepColor(after));
                }
            }
            AddText("\n", Ink);
        }
        box.Select(0, 0);
        box.ScrollToCaret();

        void AddText(string value, Color color, Font? style = null, Color? background = null)
        {
            box.Select(box.TextLength, 0);
            box.SelectionFont = style ?? Font;
            box.SelectionColor = color;
            box.SelectionBackColor = background ?? CheckerTheme.Surface;
            box.SelectedText = value.ReplaceLineEndings("\n");
        }
    }
}
