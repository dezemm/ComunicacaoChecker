namespace ComunicacaoChecker;

internal sealed partial class MainForm
{
    private string? traceSelection;

    private void OpenTrace(string? id)
    {
        traceSelection = id;
        Navigate(Page.Trace);
    }

    private void BuildTrace()
    {
        Heading("Rota de comunicação");
        var catalog = LoadCatalog();
        if (catalog is null) return;
        Subheading("Endereço da integração");
        var choice = ChoiceField("Endereço para tracert");
        choice.Items.Add(new HostChoice("Selecione uma integração", null));
        foreach (var target in catalog.All.Where(t => t.Host is not null && Target.ValidHost(t.Host)))
            choice.Items.Add(new HostChoice($"{target.Label} · {target.Host}", target));
        choice.SelectedItem = choice.Items.Cast<HostChoice>().FirstOrDefault(item => item.Target?.Id == traceSelection) ?? choice.Items[0];
        Add(choice);
        var run = ActionButton("Executar tracert", () =>
        {
            if (choice.SelectedItem is not HostChoice { Target: { Host: { } host } target }) return;
            BeginRead($"Tracert · {target.Label} · {host}", (add, token) => diagnostics.TraceRoute(host, add, token), cancelable: true);
        }, true, glyph: CheckerTheme.GlyphPlay);
        void UpdateSelection()
        {
            var target = (choice.SelectedItem as HostChoice)?.Target;
            traceSelection = target?.Id;
            run.Enabled = target is not null;
        }
        choice.SelectedIndexChanged += (_, _) => UpdateSelection();
        UpdateSelection();
        Toolbar(run);
        Note("O histórico mostra os saltos, os tempos de resposta e os trechos com indício de lentidão.");
    }

    private void BuildPing()
    {
        Heading("Teste de ping");
        Grid(2,
        [
            ("Internet local\nGateway, Google e saída para a internet", () =>
                BeginRead("Teste de ping · Internet local", diagnostics.InternetPing, cancelable: true)),
            ("Endereço manual\nTeste um IP, host ou URL", () => Navigate(Page.ManualPing))
        ], 76);
        Opens((FlowLayoutPanel)content.Controls[^1], "Endereço manual");
    }

    private void BuildManualPing()
    {
        Heading("Ping por endereço");
        Subheading("IP, host ou URL HTTP/HTTPS");
        var input = Field(new TextBox
        {
            AccessibleName = "Endereço para ping", PlaceholderText = "Ex.: 1.1.1.1", MaxLength = 2048
        }, search: false);
        var run = ActionButton("Executar ping", () =>
        {
            var host = Diagnostics.PingHost(input.Text);
            if (host is null) { ShowError("Informe um IP, host ou URL HTTP/HTTPS válido e sem credenciais."); return; }
            BeginRead($"Teste de ping · {host}", (add, token) => diagnostics.ManualPing(host, add, token), cancelable: true);
        }, true, glyph: CheckerTheme.GlyphPlay);
        input.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            run.PerformClick();
        };
        Toolbar(run);
        Note("Ao informar uma URL, o ping usa apenas o nome do servidor.");
    }
}
