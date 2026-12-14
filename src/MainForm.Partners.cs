using System.Globalization;

namespace ComunicacaoChecker;

internal sealed partial class MainForm
{
    private void BuildPartnerMenu(Page big, Page web)
    {
        Heading("Escolha o tipo de teste");
        Opens(Grid(2,
        [
            ("Comunicação com o BIG (autorizador)\nTeste o autorizador integrado ao BIG", () => Navigate(big)),
            ("WEB Estabelecimento\nTeste a página de cadastro", () => Navigate(web))
        ], 76));
    }

    private void BuildPartnerTargets(PartnerCatalog catalog, bool web)
    {
        Heading(web ? "Páginas de cadastro" : $"Autorizadores · {catalog.Name}");
        if (LoadCatalog() is null) return;
        var search = Field(new TextBox
        {
            AccessibleName = "Buscar rede ou host", PlaceholderText = "Buscar por rede ou host"
        }, search: true);
        var count = new Label { AutoSize = true, Font = CheckerTheme.Caption, ForeColor = Muted };
        Add(count);
        var targets = catalog.Select(web).ToArray();
        // Linhas compactas (nome e host em níveis distintos), até 3 colunas em telas largas. Mesmo texto e mesma busca.
        var grid = Grid(3, targets.Select(target =>
            ($"{target.Nome}\n{target.Host}{(target.Porta == 80 ? "" : $":{target.Porta}")}", (Action)(() => BeginTest(target.Id)))), 60,
            list: true);
        var compare = CultureInfo.GetCultureInfo("pt-BR").CompareInfo;
        const CompareOptions options = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
        void Filter()
        {
            var visible = 0;
            var query = search.Text.Trim();
            grid.SuspendLayout();
            try
            {
                for (var index = 0; index < targets.Length; index++)
                {
                    var target = targets[index];
                    var matches = query.Length == 0 || compare.IndexOf(target.Nome, query, options) >= 0 ||
                        compare.IndexOf(target.Host!, query, options) >= 0;
                    grid.Controls[index].Visible = matches;
                    if (matches) visible++;
                }
                count.Text = visible switch
                {
                    0 => "Nenhuma rede encontrada.",
                    1 => "1 rede",
                    _ => $"{visible} redes"
                };
            }
            finally { grid.ResumeLayout(true); }
        }
        search.TextChanged += (_, _) => Filter();
        Filter();
    }
}
