using UglyToad.PdfPig;

namespace Sigemas.Etats.Tests;

public class FichePdfTests
{
    private static (byte[] Octets, string Texte, int Pages) Ecrire(EtatFiche etat)
    {
        using var flux = new MemoryStream();
        FichePdf.Ecrire(etat, flux);
        var octets = flux.ToArray();
        using var doc = PdfDocument.Open(octets);
        return (octets, string.Join("\n", doc.GetPages().Select(p => string.Join(" ", p.GetWords().Select(w => w.Text)))).Replace('\u00a0', ' '), doc.NumberOfPages);
    }

    [Fact]
    public void Ecrire_PdfValideAvecLeContenuDeLaFiche()
    {
        var (octets, texte, _) = Ecrire(ConstructeurEtatFicheTests.Exemple());
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(octets, 0, 4));
        Assert.Contains("Institut national polytechnique", texte);
        Assert.Contains("Total général charges de personnel", texte);
        Assert.Contains("17 650", texte);
        Assert.Contains("PROVISOIRE", texte);
        Assert.Contains("Pensions CGRAE / Part Employeur", texte);
        Assert.Contains("Transfert de 12 agents", texte);
        Assert.Contains("Recrutements autorisés", texte);
        Assert.Contains("Édité le 11/12/2026 à 19:30 par aya", texte);
    }

    [Fact]
    public void Ecrire_MontantNegatif_SigneVisible()
        => Assert.Contains("-300", Ecrire(ConstructeurEtatFicheTests.Exemple()).Texte);

    [Fact]
    public void Ecrire_FicheValidee_SansProvisoire()
    {
        var (_, texte, _) = Ecrire(ConstructeurEtatFicheTests.Exemple(new Identification(DateTime.Now, "chef", "Validée", 3, false)));
        Assert.DoesNotContain("PROVISOIRE", texte);
        Assert.Contains("version 3", texte);
    }

    [Fact]
    public void Ecrire_FicheVide_PdfValide()
    {
        var etat = ConstructeurEtatFicheTests.Exemple() with
        {
            EntreesEncours = [], EntreesRappels = [], SortiesPonctuelles = [], SortiesExercice = [], Historique = [],
            Evenements = null, Commentaire = null, Anomalies = [],
        };
        var (_, texte, pages) = Ecrire(etat);
        Assert.True(pages >= 1);
        Assert.Contains("Aucune anomalie", texte);
    }

    [Fact]
    public void Ecrire_Exemple_DansLeDossierTemporaire()
    {
        using var f = File.Create(Path.Combine(Path.GetTempPath(), "sigemas-exemple-fiche.pdf"));
        FichePdf.Ecrire(ConstructeurEtatFicheTests.Exemple(), f);
        Assert.True(f.Length > 1000);
    }
}

public class FichePdfRevueTests
{
    [Fact]
    public void Montant_EspacesInsecables_PasDeCoupure()
    {
        Assert.Equal("-12 345 678 901", FichePdf.Montant(-12_345_678_901m));
        Assert.Equal("-", FichePdf.Montant(0.4m));
    }
}
