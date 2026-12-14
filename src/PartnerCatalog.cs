using System.Text.Json;

namespace ComunicacaoChecker;

internal sealed class PartnerCatalog(string prefix, string name, string resource)
{
    internal static readonly PartnerCatalog Fidelity = new("fidelidade", "Fidelidade", "ComunicacaoChecker.Fidelidade");
    internal static readonly PartnerCatalog Agreement = new("convenio", "Convênio", "ComunicacaoChecker.Convenio");

    public string BigPrefix { get; } = prefix + "-big-";
    public string WebPrefix { get; } = prefix + "-web-";
    public string Name { get; } = name;
    private sealed record Entry(string Id, string Nome, string Big, string Web);

    private readonly Lazy<Target[]> defaults = new(() =>
    {
        using var stream = typeof(PartnerCatalog).Assembly.GetManifestResourceStream(resource)!;
        var entries = JsonSerializer.Deserialize<Entry[]>(stream, Store.Json)
            ?? throw new InvalidDataException($"Catálogo de {name} indisponível.");
        return entries.SelectMany(entry => new[]
        {
            CreateTarget(prefix + "-big-" + entry.Id, entry.Nome, entry.Big),
            CreateTarget(prefix + "-web-" + entry.Id, entry.Nome, entry.Web)
        }).ToArray();
    });

    public IEnumerable<Target> All => defaults.Value;
    public IEnumerable<Target> Select(bool web) =>
        All.Where(target => target.Id.StartsWith(web ? WebPrefix : BigPrefix, StringComparison.Ordinal));

    internal static string? Category(string id) => Fidelity.GetCategory(id) ?? Agreement.GetCategory(id);

    private string? GetCategory(string id) =>
        id.StartsWith(BigPrefix, StringComparison.Ordinal) ? $"{Name} · BIG" :
        id.StartsWith(WebPrefix, StringComparison.Ordinal) ? $"{Name} · WEB" : null;

    private static Target CreateTarget(string id, string name, string url)
    {
        var address = new Uri(url);
        return new Target(id, name, address.Host, address.Port, url, null, null);
    }
}
