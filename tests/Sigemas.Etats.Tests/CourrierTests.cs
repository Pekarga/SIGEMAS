using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Sigemas.Noyau;

namespace Sigemas.Etats.Tests;

public class CourrierTests
{
    private static readonly EnTete Tete = new("Section 333 · Enseignement supérieur", "INPHB", "INPHB", "Institut national polytechnique", null, "EPA", 2027);
    private static readonly Identification Id = new(new DateTime(2026, 12, 11), "aya", "Non validée", null, true);

    private static ResultatMouvement R(TypeMouvement type, Sens sens, params (string Code, decimal Montant)[] lignes)
    {
        var v = lignes.Aggregate(Ventilation.Vide, (acc, l) => acc.Avec(CleCompte.Permanent(l.Code), l.Montant));
        return new ResultatMouvement(new MontantForfaitaire(type, sens, new DateOnly(2027, 1, 1), CleCompte.Permanent("661100"), 0m, Periode.Encours), Ventilation.Vide, v);
    }

    private static EtatCourrier Exemple() => ConstructeurCourrier.Construire(Tete,
    [
        new("OUATTARA AMARA", "278 726 P", R(TypeMouvement.GlissementCategoriel, Sens.Entree,
            ("661100", 200_000m), ("663100", 53_317m), ("648120", 46_668m), ("648110", 23_320m), ("629131", 5_000m), ("629133", 4_014m), ("629134", 45_308m))),
        new("SORO N'GONGOLO", "416 708 H", R(TypeMouvement.GlissementCategoriel, Sens.Entree, ("661100", 818_625m))),
        new(null, null, R(TypeMouvement.CapitalDeces, Sens.Entree, ("665970", 1_000_000m))),
        new("KONE", "1", R(TypeMouvement.Retraite, Sens.Sortie, ("661100", 99m))),
    ], "Commentaire général", "Observations reprises", Id);

    [Fact]
    public void Construire_ColonnesSelonLaVentilation()
    {
        var c = Exemple();
        Assert.Equal(["Glissements catégoriels", "Capital décès"], c.Mesures.Select(m => m.Titre));
        var l = c.Mesures[0].Lignes[0];
        Assert.Equal((253_317m, 46_668m, 23_320m, 9_014m, 45_308m), (l.Remuneration, l.RetraitePatronale, l.RetraiteSalariale, l.ImpotPatronal, l.ImpotSalarial));
        Assert.Equal(377_627m, l.Total);
        Assert.Equal(377_627m + 818_625m, c.Mesures[0].Total);
        Assert.Equal("(sans agent)", c.Mesures[1].Lignes[0].Nom);
        Assert.Equal(2_196_252m, c.Total);
    }

    [Fact]
    public void Construire_SansEntree_AucuneMesure()
    {
        var c = ConstructeurCourrier.Construire(Tete, [], null, null, Id);
        Assert.Empty(c.Mesures);
    }

    private static string Texte(EtatCourrier c)
    {
        var flux = new MemoryStream();
        CourrierWord.Ecrire(c, flux);
        flux.Position = 0;
        using var doc = WordprocessingDocument.Open(flux, false);
        return string.Join("\n", doc.MainDocumentPart!.Document!.Body!.Descendants<Paragraph>().Select(p => p.InnerText)).Replace('\u00a0', ' ');
    }

    [Fact]
    public void Word_EnTeteTableauxEtTotaux()
    {
        var t = Texte(Exemple());
        Assert.Contains("DIRECTION DU CONTRÔLE BUDGÉTAIRE", t);
        Assert.Contains("Monsieur le Directeur Général de l'Institut national polytechnique (INPHB)", t);
        Assert.Contains("Mesures nouvelles de la masse salariale 2027 de l'INPHB", t);
        Assert.Contains("MASSE SALARIALE 2027 (INPHB) : MESURES NOUVELLES", t);
        Assert.Contains("GLISSEMENTS CATÉGORIELS", t);
        Assert.Contains("OUATTARA AMARA", t);
        Assert.Contains("377 627", t);
        Assert.Contains("TOTAL GLISSEMENTS CATÉGORIELS", t);
        Assert.Contains("1 196 252", t);
        Assert.Contains("TOTAL DES MESURES NOUVELLES", t);
        Assert.Contains("Observations reprises", t);
        Assert.DoesNotContain("KONE", t);
    }

    [Fact]
    public void Word_SansMesure_Mention()
        => Assert.Contains("Aucune mesure nouvelle", Texte(ConstructeurCourrier.Construire(Tete, [], null, null, Id)));

    [Fact]
    public void Word_ConformeAuSchema_MemeAvecCaracteresDeControle()
    {
        var c = Exemple() with { Commentaire = "Copié\u0001 depuis un autre logiciel\u000b" };
        var flux = new MemoryStream();
        CourrierWord.Ecrire(c, flux);
        flux.Position = 0;
        using var doc = WordprocessingDocument.Open(flux, false);
        var erreurs = new DocumentFormat.OpenXml.Validation.OpenXmlValidator().Validate(doc).Select(e => e.Path?.XPath + " : " + e.Description).ToList();
        Assert.Empty(erreurs);
        Assert.Contains("Copié depuis un autre logiciel", doc.MainDocumentPart!.Document!.InnerText);
    }

    [Fact]
    public void NomsFichiers_Courrier() => Assert.Equal("Courrier_INPHB_2027.docx", NomsFichiers.Courrier("INPHB", 2027));
}
