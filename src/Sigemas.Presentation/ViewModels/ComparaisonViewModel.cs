using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Services;
using Sigemas.Etats;
using Sigemas.Noyau;
using Sigemas.Noyau.Fiches;

namespace Sigemas.Presentation.ViewModels;

public sealed record ChoixAxe(AxeComparaison Axe, string Libelle);

/// <summary>Ligne affichée de la comparaison, montants formatés.</summary>
public sealed record LigneComparaisonAffichee(string Cle, string Libelle, string ProjetA, string ProjetB, string Ecart, string Pourcentage, bool Depasse);

/// <summary>M11 : compare l'exercice choisi à un exercice de référence, par EPN, ministère ou compte ; export Excel ou PDF.</summary>
public sealed partial class ComparaisonViewModel : ViewModelBase
{
    private readonly FabriqueContexte _fabrique;
    private readonly IDialogues _dialogues;
    private readonly int _exerciceId;

    public ComparaisonViewModel(FabriqueContexte fabrique, IDialogues dialogues, int exerciceId)
    {
        (_fabrique, _dialogues, _exerciceId) = (fabrique, dialogues, exerciceId);
        using var db = fabrique.Ouvrir();
        var n1 = db.Exercices.AsNoTracking().Where(x => x.Id == exerciceId).Select(x => x.ExerciceN1).Single();
        foreach (var e in db.Exercices.AsNoTracking().Where(x => x.Id != exerciceId).OrderByDescending(x => x.ExerciceN1).ToList()) References.Add(e);
        ReferenceChoisie = References.FirstOrDefault(e => e.ExerciceN1 < n1) ?? References.FirstOrDefault();
        AxeChoisi = Axes[0];
    }

    public ObservableCollection<Exercice> References { get; } = [];
    public IReadOnlyList<ChoixAxe> Axes { get; } =
        [new(AxeComparaison.Epn, "Par EPN"), new(AxeComparaison.Section, "Par ministère"), new(AxeComparaison.Compte, "Par compte")];
    public ObservableCollection<LigneComparaisonAffichee> Lignes { get; } = [];

    [ObservableProperty] private Exercice? _referenceChoisie;
    [ObservableProperty] private ChoixAxe? _axeChoisi;
    /// <summary>Code d'un EPN ou d'une section ; vide = tout le périmètre.</summary>
    [ObservableProperty] private string _filtre = "";
    [ObservableProperty] private string? _titre;
    [ObservableProperty] private string? _total;
    [ObservableProperty] private string? _information;

    private ResultatComparaison Calculer()
    {
        if (ReferenceChoisie is null) throw new ErreurMetier("Aucun autre exercice à comparer.");
        using var db = _fabrique.Ouvrir();
        var filtre = string.IsNullOrWhiteSpace(Filtre) ? null : Filtre.Trim().ToUpperInvariant();
        return new ServiceHistorique(db).Comparer(ReferenceChoisie.Id, _exerciceId, AxeChoisi?.Axe ?? AxeComparaison.Epn, filtre);
    }

    private static LigneComparaisonAffichee Afficher(LigneComparaison l) => new(l.Cle, l.Libelle, Format.Montant(l.A.Projet), Format.Montant(l.B.Projet),
        Format.Montant(l.Ecart), TextesComparaison.Pourcentage(l.Pourcentage), l.Depasse);

    [RelayCommand]
    private void Comparer() => Executer(() =>
    {
        Information = null;
        var r = Calculer();
        Lignes.Clear();
        foreach (var l in r.Lignes) Lignes.Add(Afficher(l));
        Titre = TextesComparaison.Titre(r);
        var t = Afficher(r.Total);
        Total = $"Total : {t.ProjetA} → {t.ProjetB} FCFA, écart {t.Ecart} ({t.Pourcentage}).";
    });

    [RelayCommand]
    private void ExporterExcel() => Exporter("Classeur Excel (*.xlsx)|*.xlsx", "xlsx", ComparaisonExcel.Ecrire);

    [RelayCommand]
    private void ExporterPdf() => Exporter("Document PDF (*.pdf)|*.pdf", "pdf", ComparaisonPdf.Ecrire);

    private void Exporter(string filtre, string extension, Action<ResultatComparaison, Identification, Stream> ecrire) => Executer(() =>
    {
        Information = null;
        var r = Calculer();
        var chemin = _dialogues.ChoisirEmplacement(filtre, NomsFichiers.Comparaison(r.ExerciceA, r.ExerciceB, r.Axe, extension));
        if (chemin is null) return;
        var id = new Identification(DateTime.Now, _fabrique.Session?.Identifiant ?? "", "", null, false, "Comparaison");
        var contenu = new MemoryStream();
        ecrire(r, id, contenu);
        try
        {
            File.WriteAllBytes(chemin, contenu.ToArray());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ErreurMetier("Impossible d'écrire le fichier : il est peut-être ouvert dans un autre programme.");
        }
        using (var db = _fabrique.Ouvrir()) new ServiceHistorique(db).JournaliserExport(_exerciceId, chemin);
        Information = "Comparaison exportée : " + chemin;
    });
}
