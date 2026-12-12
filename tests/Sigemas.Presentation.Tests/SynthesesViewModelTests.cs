using ClosedXML.Excel;
using DocumentFormat.OpenXml.Packaging;
using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Presentation.ViewModels;

namespace Sigemas.Presentation.Tests;

/// <summary>Lot L5 : synthèses et cadrage, courrier Word, paquets d'échange.</summary>
public class SynthesesViewModelTests : BaseEcran, IDisposable
{
    private readonly string _dossier = Directory.CreateTempSubdirectory("sigemas-l5-").FullName;

    void IDisposable.Dispose()
    {
        Directory.Delete(_dossier, true);
        Dispose();
    }

    private SynthesesViewModel Vm(string qui = "admin") => new(Fabrique(qui), Dialogues, ExerciceId);

    [Fact]
    public void Sections_ToutesPuisChaqueSection()
    {
        var vm = Vm();
        Assert.Equal(["Toutes les sections", "333 · Enseignement supérieur"], vm.Sections.Select(s => s.Libelle));
        Assert.Null(vm.SectionChoisie?.Id);
    }

    [Fact]
    public void ExporterExcel_RecapNationalEcritEtJournalise()
    {
        var vm = Vm();
        Dialogues.Emplacement = Path.Combine(_dossier, "recap.xlsx");
        vm.ExporterExcelCommand.Execute(null);

        Assert.Null(vm.Erreur);
        Assert.Equal("Recapitulatif_2027.xlsx", Dialogues.NomPropose);
        using var wb = new XLWorkbook(Dialogues.Emplacement);
        Assert.Contains("NATIONAL", wb.Worksheet(1).Cell(4, 1).GetString());
        Assert.Contains("Récapitulatif exporté", vm.Information);
        using var db = Fabrique("admin").Ouvrir();
        Assert.Single(db.Journal.AsNoTracking().Where(j => j.TypeObjet == "Recapitulatif").ToList());
    }

    [Fact]
    public void ExporterPdf_SyntheseDUneSection()
    {
        var vm = Vm();
        vm.SectionChoisie = vm.Sections[1];
        Dialogues.Emplacement = Path.Combine(_dossier, "s.pdf");
        vm.ExporterPdfCommand.Execute(null);
        Assert.Null(vm.Erreur);
        Assert.Equal("Synthese_333_2027.pdf", Dialogues.NomPropose);
        Assert.True(new FileInfo(Dialogues.Emplacement).Length > 1000);
    }

    [Fact]
    public void Cadrage_AdministrateurEnregistre_EtNouveauCadrageAffiche()
    {
        var vm = Vm();
        Assert.True(vm.PeutModifierCadrage);
        vm.CadrageTransmis = "212 193 488 789";
        vm.MesuresNouvelles = "3 000 000 000";
        vm.TransfertsSolde = "";
        vm.MesuresAdditionnelles = "0";
        vm.SortiesCarriere = "-2 710 457 391";
        vm.EnregistrerCadrageCommand.Execute(null);
        Assert.Null(vm.Erreur);

        var relu = Vm();
        Assert.Equal("212 483 031 398", relu.NouveauCadrage.Replace(' ', ' ').Replace(' ', ' '));
        Assert.False(Vm("aya").PeutModifierCadrage);
    }

    [Fact]
    public void Cadrage_MontantIllisible_Erreur()
    {
        var vm = Vm();
        vm.CadrageTransmis = "12.5";
        vm.EnregistrerCadrageCommand.Execute(null);
        Assert.Equal("Cadrage transmis : montant illisible (12.5).", vm.Erreur);
    }

    [Fact]
    public void Fiche_CourrierWord()
    {
        var fiche = new FicheViewModel(Fabrique("aya"), Dialogues, ExerciceId, Inphb);
        Dialogues.Emplacement = Path.Combine(_dossier, "courrier.docx");
        fiche.ExporterCourrierCommand.Execute(null);
        Assert.Null(fiche.Erreur);
        Assert.Equal("Courrier_INPHB_2027.docx", Dialogues.NomPropose);
        using var doc = WordprocessingDocument.Open(Dialogues.Emplacement, false);
        Assert.Contains("MESURES NOUVELLES", doc.MainDocumentPart!.Document!.InnerText);
    }

    [Fact]
    public void Paquet_ExporteDepuisLaFichePuisImporteDepuisLAccueil()
    {
        var fiche = new FicheViewModel(Fabrique("aya"), Dialogues, ExerciceId, Inphb);
        fiche.PriseEnCompte = "Observations reprises";
        fiche.EnregistrerComplementsCommand.Execute(null);
        Dialogues.Emplacement = Path.Combine(_dossier, "paquet.sgp");
        fiche.ExporterPaquetCommand.Execute(null);
        Assert.Null(fiche.Erreur);
        Assert.StartsWith("Paquet_INPHB_2027_", Dialogues.NomPropose);
        Assert.Contains("Empreinte", fiche.Information);

        var accueil = new AccueilViewModel(Fabrique("admin"), Dialogues);
        Dialogues.Fichier = Dialogues.Emplacement;
        Dialogues.Reponse = false;
        accueil.ImporterPaquetCommand.Execute(null);
        Assert.Null(accueil.Information);

        Dialogues.Reponse = true;
        accueil.ImporterPaquetCommand.Execute(null);
        Assert.Null(accueil.Erreur);
        Assert.Contains("Paquet de INPHB importé", accueil.Information);
        using var db = Fabrique("admin").Ouvrir();
        Assert.Equal("Observations reprises", db.ComplementsFiche.AsNoTracking().Single().PriseEnCompte);
    }

    [Fact]
    public void ImporterPaquet_PlusieursPaquetsDUnCoup_UneSeuleConfirmation()
    {
        var chemins = new List<string>();
        foreach (var (epn, code) in new[] { (Inphb, "INPHB"), (Ensea, "ENSEA") })
        {
            var fiche = new FicheViewModel(Fabrique("admin"), Dialogues, ExerciceId, epn);
            Dialogues.Emplacement = Path.Combine(_dossier, code + ".sgp");
            fiche.ExporterPaquetCommand.Execute(null);
            chemins.Add(Dialogues.Emplacement);
        }
        var accueil = new AccueilViewModel(Fabrique("admin"), Dialogues);
        Dialogues.Fichiers = chemins;
        Dialogues.Reponse = true;
        accueil.ImporterPaquetCommand.Execute(null);
        Assert.Null(accueil.Erreur);
        Assert.Contains("2 paquets", Dialogues.DerniereQuestion);
        Assert.Contains("INPHB", Dialogues.DerniereQuestion);
        Assert.Contains("ENSEA", Dialogues.DerniereQuestion);
        Assert.Equal("2 paquets importés : INPHB, ENSEA.", accueil.Information);
    }

    [Fact]
    public void ImporterPaquet_ModificationsLocalesPosterieures_Avertit()
    {
        var fiche = new FicheViewModel(Fabrique("aya"), Dialogues, ExerciceId, Inphb);
        Dialogues.Emplacement = Path.Combine(_dossier, "p.sgp");
        fiche.ExporterPaquetCommand.Execute(null);
        fiche.Commentaire = "Modifié après l'envoi";
        fiche.EnregistrerComplementsCommand.Execute(null);

        var accueil = new AccueilViewModel(Fabrique("admin"), Dialogues);
        Dialogues.Fichier = Dialogues.Emplacement;
        Dialogues.Reponse = false;
        accueil.ImporterPaquetCommand.Execute(null);
        Assert.Contains("ATTENTION", Dialogues.DerniereQuestion);
    }

    [Fact]
    public void ImporterPaquet_FichierQuelconque_Erreur()
    {
        var f = Path.Combine(_dossier, "x.sgp");
        File.WriteAllText(f, "pas un paquet");
        var accueil = new AccueilViewModel(Fabrique("admin"), Dialogues);
        Dialogues.Fichier = f;
        accueil.ImporterPaquetCommand.Execute(null);
        Assert.Equal("Ce fichier n'est pas un paquet d'échange SIGEMAS lisible.", accueil.Erreur);
    }
}

public class AccueilSynthesesTests : BaseEcran
{
    [Fact]
    public void Accueil_ProposeLesSynthesesDeLExerciceChoisi()
    {
        var accueil = new AccueilViewModel(Fabrique("aya"), Dialogues);
        Assert.NotNull(accueil.Syntheses);
        Assert.False(accueil.Syntheses!.PeutModifierCadrage);
    }
}
