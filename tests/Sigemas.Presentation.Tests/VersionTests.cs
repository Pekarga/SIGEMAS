using System.Text.RegularExpressions;
using Sigemas.Presentation;

namespace Sigemas.Presentation.Tests;

public class VersionTests
{
    private static string Racine()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "SIGEMAS.slnx"))) d = d.Parent;
        return d?.FullName ?? throw new InvalidOperationException("Racine du dépôt introuvable.");
    }

    [Fact]
    public void Numero_EstCeluiDuDepot()
    {
        var props = File.ReadAllText(Path.Combine(Racine(), "Directory.Build.props"));
        var attendu = Regex.Match(props, "<Version>([0-9]+\\.[0-9]+\\.[0-9]+)</Version>").Groups[1].Value;
        Assert.NotEmpty(attendu);
        Assert.Equal(attendu, VersionApplication.Numero);
        Assert.StartsWith($"Version {attendu}", VersionApplication.Texte);
    }

    [Fact]
    public void Historique_DecritLaVersionCourante()
    {
        var historique = File.ReadAllText(Path.Combine(Racine(), "HISTORIQUE-DES-VERSIONS.md"));
        var premiere = Regex.Match(historique, "^## Version ([0-9.]+)", RegexOptions.Multiline).Groups[1].Value;
        Assert.Equal(VersionApplication.Numero, premiere);
        Assert.NotEmpty(VersionApplication.Nouveautes(historique, VersionApplication.Numero));
    }

    [Fact]
    public void Nouveautes_SectionDeLaVersionSeulement()
    {
        const string md = "# Historique\n\n## Version 1.1.0 (15/12/2026)\n\n- Installateur\n\n## Version 1.0.0 (14/12/2026)\n\n- Fiche EPN\n";
        Assert.Equal("- Installateur", VersionApplication.Nouveautes(md, "1.1.0"));
        Assert.Equal("- Fiche EPN", VersionApplication.Nouveautes(md, "1.0.0"));
        Assert.Equal("", VersionApplication.Nouveautes(md, "9.9.9"));
    }
}
