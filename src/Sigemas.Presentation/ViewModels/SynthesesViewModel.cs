using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Services;
using Sigemas.Etats;
using Sigemas.Noyau;

namespace Sigemas.Presentation.ViewModels;

/// <summary>Section proposée pour la synthèse ; Id null = toutes les sections (récapitulatif).</summary>
public sealed record ChoixSection(int? Id, string? Code, string Libelle);

/// <summary>M10 : récapitulatif des EPN et synthèse par ministère en Excel ou PDF ; cadrage de l'exercice (administrateur).</summary>
public sealed partial class SynthesesViewModel : ViewModelBase
{
    private readonly FabriqueContexte _fabrique;
    private readonly IDialogues _dialogues;
    private readonly int _exerciceId;
    private readonly int _exerciceN1;

    public SynthesesViewModel(FabriqueContexte fabrique, IDialogues dialogues, int exerciceId)
    {
        (_fabrique, _dialogues, _exerciceId) = (fabrique, dialogues, exerciceId);
        PeutModifierCadrage = fabrique.Session?.PeutAdministrer == true;
        using var db = fabrique.Ouvrir();
        _exerciceN1 = db.Exercices.AsNoTracking().Where(x => x.Id == exerciceId).Select(x => x.ExerciceN1).Single();
        var session = fabrique.Session;
        var codes = db.Epns.AsNoTracking().Where(e => e.ExerciceId == exerciceId).Select(e => new { e.Code, e.SectionId }).ToList()
            .Where(e => session?.PeutSaisir(e.Code) == true).Select(e => e.SectionId).ToHashSet();
        Sections.Add(new ChoixSection(null, null, "Toutes les sections"));
        foreach (var s in db.Sections.AsNoTracking().OrderBy(s => s.Code).ToList().Where(s => codes.Contains(s.Id)))
            Sections.Add(new ChoixSection(s.Id, s.Code, $"{s.Code} · {s.Libelle}"));
        SectionChoisie = Sections[0];
        Executer(ChargerCadrage);
    }

    public ObservableCollection<ChoixSection> Sections { get; } = [];
    public bool PeutModifierCadrage { get; }

    [ObservableProperty] private ChoixSection? _sectionChoisie;
    [ObservableProperty] private string _cadrageTransmis = "";
    [ObservableProperty] private string _mesuresNouvelles = "";
    [ObservableProperty] private string _transfertsSolde = "";
    [ObservableProperty] private string _mesuresAdditionnelles = "";
    [ObservableProperty] private string _sortiesCarriere = "";
    [ObservableProperty] private string _nouveauCadrage = "";
    [ObservableProperty] private string? _information;

    private void ChargerCadrage()
    {
        using var db = _fabrique.Ouvrir();
        var k = new ServiceSyntheses(db).Cadrage(_exerciceId);
        CadrageTransmis = k is null ? "" : Format.MontantEditable(k.CadrageTransmis);
        MesuresNouvelles = k is null ? "" : Format.MontantEditable(k.MesuresNouvelles);
        TransfertsSolde = k is null ? "" : Format.MontantEditable(k.TransfertsSolde);
        MesuresAdditionnelles = k is null ? "" : Format.MontantEditable(k.MesuresAdditionnelles);
        SortiesCarriere = k is null ? "" : Format.MontantEditable(k.SortiesCarriere);
        NouveauCadrage = k is null ? "" : Format.Montant(k.NouveauCadrage);
    }

    private static decimal MontantOuZero(string texte, string libelle)
        => string.IsNullOrWhiteSpace(texte) ? 0m : Format.ExigerMontant(texte, libelle);

    [RelayCommand]
    private void EnregistrerCadrage() => Executer(() =>
    {
        var transmis = MontantOuZero(CadrageTransmis, "Cadrage transmis");
        var mesures = MontantOuZero(MesuresNouvelles, "Mesures nouvelles");
        var transferts = MontantOuZero(TransfertsSolde, "Transferts de solde");
        var additionnelles = MontantOuZero(MesuresAdditionnelles, "Mesures additionnelles");
        var sorties = MontantOuZero(SortiesCarriere, "Sorties de carrière");
        using (var db = _fabrique.Ouvrir()) new ServiceSyntheses(db).EnregistrerCadrage(_exerciceId, transmis, mesures, transferts, additionnelles, sorties);
        ChargerCadrage();
    });

    [RelayCommand]
    private void ExporterExcel() => Exporter("Classeur Excel (*.xlsx)|*.xlsx", "xlsx", RecapExcel.Ecrire);

    [RelayCommand]
    private void ExporterPdf() => Exporter("Document PDF (*.pdf)|*.pdf", "pdf", RecapPdf.Ecrire);

    private void Exporter(string filtre, string extension, Action<DonneesRecap, Identification, Stream> ecrire) => Executer(() =>
    {
        Information = null;
        var chemin = _dialogues.ChoisirEmplacement(filtre, NomsFichiers.Recap(_exerciceN1, SectionChoisie?.Code, extension));
        if (chemin is null) return;
        using var db = _fabrique.Ouvrir();
        var service = new ServiceSyntheses(db);
        var donnees = service.Recapitulatif(_exerciceId, SectionChoisie?.Id);
        var lignes = donnees.Recap.Sections.SelectMany(s => s.Lignes).ToList();
        var nonValidees = lignes.Count(l => l.Statut != "Validée");
        var id = new Identification(DateTime.Now, _fabrique.Session?.Identifiant ?? "", nonValidees > 0 ? $"provisoire ({nonValidees} fiche(s) non validée(s))" : "définitif",
            null, nonValidees > 0 || lignes.Count == 0, SectionChoisie?.Id is null ? "Récapitulatif" : "Synthèse");
        var contenu = new MemoryStream();
        ecrire(donnees, id, contenu);
        try
        {
            File.WriteAllBytes(chemin, contenu.ToArray());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ErreurMetier("Impossible d'écrire le fichier : il est peut-être ouvert dans un autre programme.");
        }
        service.JournaliserExport(_exerciceId, chemin);
        Information = (SectionChoisie?.Id is null ? "Récapitulatif exporté : " : "Synthèse exportée : ") + chemin;
    });
}
