using System.Text.RegularExpressions;

namespace ComunicacaoChecker;

/// <summary>
/// Saída do "netsh int ip reset". Na maioria dos Windows o comando redefine tudo, mas não consegue redefinir uma chave
/// protegida do sistema: no meio da saída aparece "Resetting , failed." seguido de "Access is denied.", e o código de saída é 1.
/// Esse caso é tratado como concluído; qualquer outra falha continua como "Falha ou execução parcial".
/// </summary>
internal static partial class NetshReset
{
    /// <summary>
    /// Verdadeiro só quando: código 0 ou 1; a única falha da saída é o par "Resetting , failed." + "Access is denied."
    /// (em linhas seguidas, em qualquer posição); e todas as demais linhas são "Resetting …, OK!" (ao menos uma) ou o aviso
    /// final de reinício. Qualquer outra linha (erro em chave com nome, mensagem desconhecida) devolve falso.
    /// </summary>
    public static bool OnlyProtectedKeyDenied(int? exit, string output)
    {
        if (exit is not (0 or 1)) return false;
        var lines = output.Split('\n').Select(l => l.Trim()).Where(l => l.Length != 0).ToArray();
        var pairs = 0;
        var ok = 0;
        for (var i = 0; i < lines.Length; i++)
        {
            if (ResetOk().IsMatch(lines[i])) { ok++; continue; }
            if (Restart().IsMatch(lines[i])) continue;
            if (UnnamedFailed().IsMatch(lines[i]) && i + 1 < lines.Length && Denied().IsMatch(lines[i + 1])) { pairs++; i++; continue; }
            return false;
        }
        return pairs > 0 && ok > 0;
    }

    // "Resetting Interface, OK!" / "Redefinindo Interface, OK!" (o nome pode estar vazio: "Resetting , OK!").
    [GeneratedRegex(@"^(?:Resetting|Redefinindo)\b[^,]*,\s*OK!?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ResetOk();

    // "Resetting , failed." / "Redefinindo , falha." — somente a chave sem nome.
    [GeneratedRegex(@"^(?:Resetting|Redefinindo)\s*,\s*(?:failed|falhou|falha)\.?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UnnamedFailed();

    [GeneratedRegex(@"^(?:Access is denied|Acesso negado|O acesso foi negado)\.?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Denied();

    // Aviso final: "Restart the computer to complete this action." / "Reinicie o computador para concluir esta ação."
    [GeneratedRegex(@"^(?:Restart the computer to complete this action|Reinicie o computador para (?:concluir|completar) esta ação)\.?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Restart();
}
