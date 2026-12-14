using System.Text;

namespace ComunicacaoChecker;

internal sealed partial class MainForm
{
    private sealed record Attempt(Guid Id, string Text) { public override string ToString() => Text; }
    private Label? resultHeading;
    private TextBox? stepDetails;
    private Button? retest;
    private Button? traceFromResult;
    private Guid? displayedOperation;
    private bool updatingSteps;
    private bool followLatest;

    private void BuildResults()
    {
        Eyebrow("Operação");
        resultHeading = new Label { Text = "Etapas da operação", AutoSize = true, Font = IsCompact ? CheckerTheme.HeadingCompact : CheckerTheme.Heading, ForeColor = Ink };
        Add(resultHeading);
        resultHeading.Margin = new Padding(resultHeading.Margin.Left, 0, 0, Px(8));
        attempts = ChoiceField("Operações no histórico");
        attempts.SelectionChangeCommitted += (_, _) =>
        {
            shownOperation = (attempts.SelectedItem as Attempt)?.Id;
            FillResults();
        };
        Add(attempts);
        steps = new ListView { View = View.Details, FullRowSelect = true, GridLines = false, MultiSelect = false,
            Height = Px(206), AccessibleName = "Resultados por etapa", HideSelection = false };
        StyleStepTable(steps);
        steps.Columns.Add("Etapa", Px(155));
        steps.Columns.Add("Estado", Px(150));
        steps.Columns.Add("Resultado", Px(365));
        steps.Resize += (_, _) =>
        {
            var width = steps.ClientSize.Width - SystemInformation.VerticalScrollBarWidth;
            // O selo de estado (ícone + texto) nunca é cortado; em janelas estreitas a coluna Etapa cede espaço.
            steps.Columns[1].Width = Math.Max(Px(158), width * 26 / 100);
            steps.Columns[0].Width = Math.Max(Px(88), Math.Min(width * 24 / 100, width - steps.Columns[1].Width - Px(125)));
            steps.Columns[2].Width = Math.Max(Px(125), width - steps.Columns[0].Width - steps.Columns[1].Width);
        };
        steps.SelectedIndexChanged += (_, _) =>
        {
            if (updatingSteps || steps.SelectedItems.Count == 0) return;
            followLatest = false;
            ShowSelectedStep();
        };
        Add(steps);
        Subheading("Detalhes da etapa");
        stepDetails = Preview("");
        // Saída técnica em estilo terminal: fundo escuro, monoespaçada.
        stepDetails.BackColor = CheckerTheme.Terminal;
        stepDetails.ForeColor = CheckerTheme.TerminalText;
        stepDetails.Height = Px(145);
        stepDetails.AccessibleName = "Detalhes da etapa";
        Add(stepDetails);
        retest = ActionButton("Testar novamente", () =>
        {
            var operation = state.Operations.Find(o => o.Id == shownOperation);
            if (operation?.TargetId is { } id) BeginTest(id, true, operation.Id);
        }, true, glyph: CheckerTheme.GlyphRefresh);
        traceFromResult = ActionButton("Tracert", () => OpenTrace(state.Operations.Find(o => o.Id == shownOperation)?.TargetId), glyph: CheckerTheme.GlyphRoute);
        Toolbar(retest, traceFromResult, ActionButton("Gerar relatório da operação", () => Navigate(Page.Report), glyph: CheckerTheme.GlyphReport));
        AddFollowups(includeRetest: false);
        displayedOperation = null;
        followLatest = true;
        FillResults();
    }

    private void FillResults()
    {
        if (steps is null || attempts is null || resultHeading is null) return;
        var selected = state.Operations.Find(o => o.Id == shownOperation) ?? state.Operations.LastOrDefault();
        shownOperation = selected?.Id;
        if (attempts.Items.Count != state.Operations.Count)
        {
            attempts.BeginUpdate();
            attempts.Items.Clear();
            foreach (var o in state.Operations.AsEnumerable().Reverse())
                attempts.Items.Add(new Attempt(o.Id, $"{o.Time:dd/MM HH:mm:ss} · {o.Title}"));
            attempts.EndUpdate();
        }
        if ((attempts.SelectedItem as Attempt)?.Id != shownOperation)
            attempts.SelectedItem = attempts.Items.Cast<Attempt>().FirstOrDefault(item => item.Id == shownOperation);
        resultHeading.Text = selected?.Title ?? "Nenhuma operação registrada";
        if (retest is not null) retest.Enabled = selected?.TargetId is not null;
        if (traceFromResult is not null) traceFromResult.Enabled = selected?.TargetId is not null;
        var items = selected?.Steps ?? [];
        if (displayedOperation == shownOperation && steps.Items.Cast<ListViewItem>().Select(item => item.Tag).SequenceEqual(items.Cast<object>()))
        {
            ShowSelectedStep();
            return;
        }
        if (displayedOperation != shownOperation) followLatest = true;
        var index = !followLatest && steps.SelectedIndices.Count > 0 ? steps.SelectedIndices[0] : items.Count - 1;
        displayedOperation = shownOperation;
        updatingSteps = true;
        steps.BeginUpdate();
        steps.Items.Clear();
        foreach (var step in items)
        {
            var row = new ListViewItem([step.Name, step.Status, Report.FirstLine(step)]) { Tag = step };
            row.ToolTipText = $"{step.Name} — {step.Status}\n{Report.FirstLine(step)}";
            row.UseItemStyleForSubItems = false;
            row.SubItems[1].ForeColor = StepColor(step);
            steps.Items.Add(row);
        }
        if (index >= 0 && index < steps.Items.Count)
        {
            steps.Items[index].Selected = true;
            steps.Items[index].EnsureVisible();
        }
        steps.EndUpdate();
        updatingSteps = false;
        ShowSelectedStep();
    }
    private static Color StepColor(Step step) => CheckerTheme.Foreground(CheckerTheme.ToneFor(step));
    private void ShowSelectedStep()
    {
        if (stepDetails is null || steps is null) return;
        var text = steps.SelectedItems.Count > 0 && steps.SelectedItems[0].Tag is Step step
            ? $"{step.Name} — {step.Status}\n{step.Summary}" +
              (string.IsNullOrWhiteSpace(step.Details) ? "" : $"\n\nSaída técnica\n{step.Details}")
            : "Os detalhes aparecem conforme as etapas são registradas.";
        text = text.ReplaceLineEndings(Environment.NewLine);
        if (stepDetails.Text != text) stepDetails.Text = text;
    }
    private static TextBox Preview(string text, bool technical = true) => new InsetTextBox
    {
        Text = text.ReplaceLineEndings(Environment.NewLine), Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical,
        BackColor = CheckerTheme.Surface, ForeColor = Ink, Font = technical ? CheckerTheme.Mono : CheckerTheme.Body,
        BorderStyle = BorderStyle.FixedSingle, AccessibleName = "Texto para consulta"
    };
    internal static void WriteReport(string file, State state, string boot) =>
        File.WriteAllText(file, Report.Compose(state, boot).ReplaceLineEndings(Environment.NewLine), new UTF8Encoding(true));
    private void Export()
    {
        using var dialog = new SaveFileDialog { Title = "Exportar relatório da operação", Filter = "Relatório de texto (*.txt)|*.txt",
            FileName = $"Comunicacao-Checker-{DateTime.Now:yyyyMMdd-HHmmss}.txt", DefaultExt = "txt", AddExtension = true };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try { WriteReport(dialog.FileName, state, boot); status.Text = "Relatório exportado."; }
        catch (Exception ex) { ShowError(ex.Message); }
    }
}
