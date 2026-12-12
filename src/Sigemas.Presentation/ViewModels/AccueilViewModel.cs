using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Echanges;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Services;
using Sigemas.Imports;
using Sigemas.Noyau;

namespace Sigemas.Presentation.ViewModels;

/// <summary>Choix de l'exercice et de l'EPN ; pour l'administrateur : ouverture d'exercice, ajout, modification et suppression d'EPN.</summary>
public sealed partial class AccueilViewModel : ViewModelBase
{
    private readonly FabriqueContexte _fabrique;

    public AccueilViewModel(FabriqueContexte fabrique, IDialogues dialogues)
    {
        _fabrique = fabrique;
        Dialogues = dialogues;
        EstAdministrateur = fabrique.Session?.PeutAdministrer == true;
        ChargerExercices(null);
    }

    public IDialogues Dialogues { get; }
    public bool EstAdministrateur { get; }
    public string Utilisateur => _fabrique.Session?.Identifiant ?? "";
    public ObservableCollection<Exercice> Exercices { get; } = [];
    public ObservableCollection<Epn> Epns { get; } = [];
    public IReadOnlyList<TypeEpn> TypesEpn { get; } = Enum.GetValues<TypeEpn>();

    public event Action<Exercice, Epn>? EpnOuvert;

    [ObservableProperty] private Exercice? _exerciceChoisi;
    [ObservableProperty] private Epn? _epnChoisi;
    [ObservableProperty] private string _nouveauCodeSection = "";
    [ObservableProperty] private string _nouveauLibelleSection = "";
    [ObservableProperty] private string _nouveauCode = "";
    [ObservableProperty] private string _nouveauSigle = "";
    [ObservableProperty] private string _nouveauNom = "";
    [ObservableProperty] private TypeEpn _nouveauType = TypeEpn.EPA;
    [ObservableProperty] private string _nouveauChargeEtude = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(EnModification), nameof(TitreFormulaire))] private Epn? _epnEnModification;

    [ObservableProperty] private string? _information;

    /// <summary>Récapitulatif, synthèse par ministère et cadrage de l'exercice choisi.</summary>
    [ObservableProperty] private SynthesesViewModel? _syntheses;

    /// <summary>Comparaison de l'exercice choisi avec un autre exercice.</summary>
    [ObservableProperty] private ComparaisonViewModel? _comparaison;

    /// <summary>Guide DCB : l'exécution N est arrêtée fin mai ou fin juin, puis portée sur 12 mois.</summary>
    public IReadOnlyList<int> MoisReferencePossibles { get; } = [5, 6];
    [ObservableProperty] private int _moisReference = 6;

    /// <summary>Taux de la prime d'intéressement en pourcentage des recettes recouvrées.</summary>
    [ObservableProperty] private decimal _tauxInteressement = 15m;

    public bool EnModification => EpnEnModification is not null;
    public string TitreFormulaire => EpnEnModification is { } e ? $"Modifier l'EPN {e.Code}" : "Ajouter un EPN";

    partial void OnExerciceChoisiChanged(Exercice? value)
    {
        ChargerEpns();
        MoisReference = value?.Parametres.MoisReference ?? 6;
        TauxInteressement = (value?.Parametres.TauxInteressement ?? 0.15m) * 100m;
        Syntheses = value is null || _fabrique.Session is null ? null : new SynthesesViewModel(_fabrique, Dialogues, value.Id);
        Comparaison = value is null || _fabrique.Session is null ? null : new ComparaisonViewModel(_fabrique, Dialogues, value.Id);
    }

    private void ChargerExercices(int? choisir)
    {
        using var db = _fabrique.Ouvrir();
        Exercices.Clear();
        foreach (var c in new ServiceReferentiels(db).Exercices()) Exercices.Add(c);
        ExerciceChoisi = Exercices.FirstOrDefault(c => c.Id == choisir) ?? Exercices.FirstOrDefault();
    }

    private void ChargerEpns(int? choisir = null)
    {
        Epns.Clear();
        if (ExerciceChoisi is null) return;
        using var db = _fabrique.Ouvrir();
        foreach (var e in new ServiceReferentiels(db).EpnAccessibles(ExerciceChoisi.Id)) Epns.Add(e);
        EpnChoisi = Epns.FirstOrDefault(e => e.Id == choisir) ?? Epns.FirstOrDefault();
    }

    private void ViderFormulaire()
    {
        EpnEnModification = null;
        NouveauCode = NouveauSigle = NouveauNom = NouveauChargeEtude = "";
        NouveauType = TypeEpn.EPA;
    }

    [RelayCommand]
    private void OuvrirExercice() => Executer(() =>
    {
        var exercice = Exercices.Count > 0 ? Exercices.Max(c => c.ExerciceN1) + 1 : DateTime.Today.Year + 1;
        int id;
        using (var db = _fabrique.Ouvrir()) id = new ServiceExercice(db).Ouvrir(exercice).Id;
        ChargerExercices(id);
    });

    [RelayCommand]
    private void AjouterEpn() => Executer(() =>
    {
        if (ExerciceChoisi is null) throw new ErreurMetier("Choisissez d'abord un exercice.");
        int id;
        using (var db = _fabrique.Ouvrir())
            id = new ServiceReferentiels(db).AjouterEpn(ExerciceChoisi.Id, NouveauCodeSection, NouveauLibelleSection, NouveauCode, NouveauSigle, NouveauNom, NouveauType, NouveauChargeEtude).Id;
        ViderFormulaire();
        ChargerEpns(id);
    });

    /// <summary>Recopie l'EPN choisi dans le formulaire pour le corriger.</summary>
    [RelayCommand]
    private void ModifierEpnChoisi() => Executer(() =>
    {
        if (EpnChoisi is null) throw new ErreurMetier("Choisissez l'EPN à modifier.");
        var e = EpnChoisi;
        using (var db = _fabrique.Ouvrir())
        {
            var section = db.Sections.Single(s => s.Id == e.SectionId);
            NouveauCodeSection = section.Code;
            NouveauLibelleSection = section.Libelle;
        }
        NouveauCode = e.Code;
        NouveauSigle = e.Sigle;
        NouveauNom = e.Nom;
        NouveauType = e.Type;
        NouveauChargeEtude = e.ChargeEtude ?? "";
        EpnEnModification = e;
    });

    [RelayCommand]
    private void EnregistrerModifications() => Executer(() =>
    {
        if (EpnEnModification is not { } e) throw new ErreurMetier("Aucun EPN en cours de modification.");
        using (var db = _fabrique.Ouvrir())
            new ServiceReferentiels(db).ModifierEpn(e.Id, NouveauCodeSection, NouveauLibelleSection, NouveauCode, NouveauSigle, NouveauNom, NouveauType, NouveauChargeEtude);
        ViderFormulaire();
        ChargerEpns(e.Id);
    });

    [RelayCommand]
    private void AnnulerModification() => ViderFormulaire();

    [RelayCommand]
    private void SupprimerEpnChoisi() => Executer(() =>
    {
        if (EpnChoisi is not { } e) throw new ErreurMetier("Choisissez l'EPN à supprimer.");
        if (!Dialogues.Confirmer($"Supprimer l'EPN {e.Code} ({e.Nom}) de l'exercice ?")) return;
        using (var db = _fabrique.Ouvrir()) new ServiceReferentiels(db).SupprimerEpn(e.Id);
        if (EpnEnModification?.Id == e.Id) ViderFormulaire();
        ChargerEpns();
    });

    [RelayCommand]
    private void OuvrirEpn() => Executer(() =>
    {
        if (ExerciceChoisi is null || EpnChoisi is null) throw new ErreurMetier("Choisissez un exercice et un EPN.");
        EpnOuvert?.Invoke(ExerciceChoisi, EpnChoisi);
    });

    /// <summary>Administrateur : charge ou remplace une grille indiciaire depuis un classeur (contrôle CI-02).</summary>
    [RelayCommand]
    private void ImporterGrille() => Executer(() =>
    {
        Information = null;
        var chemin = Dialogues.ChoisirFichier("Classeur Excel (*.xlsx)|*.xlsx;*.xlsm");
        if (chemin is null) return;
        var nom = Dialogues.Demander("Nom de la grille (par exemple « Statut général ») :");
        if (string.IsNullOrWhiteSpace(nom)) return;
        byte[] contenu;
        try { contenu = File.ReadAllBytes(chemin); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ErreurMetier("Impossible de lire le fichier : il est peut-être ouvert dans un autre programme.");
        }
        int n;
        using (var db = _fabrique.Ouvrir()) n = new ServiceImports(db).ImporterGrille(nom, Path.GetFileName(chemin), contenu, null);
        Information = $"Grille « {nom.Trim()} » importée : {n} indices.";
    });

    /// <summary>ADR-002 : remplace les données d'un EPN par celles d'un paquet reçu d'un autre poste, après confirmation.</summary>
    [RelayCommand]
    private void ImporterPaquet() => Executer(() =>
    {
        Information = null;
        var chemin = Dialogues.ChoisirFichier("Paquet SIGEMAS (*.sgp)|*.sgp");
        if (chemin is null) return;
        byte[] contenu;
        try { contenu = File.ReadAllBytes(chemin); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ErreurMetier("Impossible de lire le fichier : il est peut-être ouvert dans un autre programme.");
        }
        ResumePaquet r;
        using (var db = _fabrique.Ouvrir()) r = new ServicePaquets(db).Lire(contenu);
        var question = $"Paquet de {r.CodeEpn} ({r.Sigle}), exercice {r.ExerciceN1}, émis par {r.Emetteur} sur {r.Poste} le {r.LeUtc.ToLocalTime():dd/MM/yyyy à HH:mm} : "
            + $"{r.Agents} agent(s), {r.Mouvements} mouvement(s).{Environment.NewLine}Empreinte SHA-256 : {r.Empreinte}{Environment.NewLine}{Environment.NewLine}"
            + (r.DerniereModificationLocale is DateTime d && d > r.LeUtc
                ? $"ATTENTION : {r.CodeEpn} a été modifié sur ce poste le {d.ToLocalTime():dd/MM/yyyy à HH:mm}, après l'émission du paquet. Ces modifications seront perdues.{Environment.NewLine}{Environment.NewLine}"
                : "")
            + $"Les données de {r.CodeEpn} sur ce poste seront remplacées par celles du paquet. Continuer ?";
        if (!Dialogues.Confirmer(question)) return;
        using (var db = _fabrique.Ouvrir()) new ServicePaquets(db).Importer(contenu);
        ChargerEpns(EpnChoisi?.Id);
        Information = $"Paquet de {r.CodeEpn} importé ({r.Mouvements} mouvement(s)).";
    });

    /// <summary>Administrateur (RG-11, ADR-002) : clôture l'exercice choisi après confirmation ; les fiches sont figées.</summary>
    [RelayCommand]
    private void CloturerExercice() => Executer(() =>
    {
        Information = null;
        if (ExerciceChoisi is null) throw new ErreurMetier("Choisissez d'abord un exercice.");
        if (ExerciceChoisi.Statut == StatutExercice.Clos) throw new ErreurMetier($"L'exercice {ExerciceChoisi.ExerciceN1} est déjà clôturé.");
        IReadOnlyList<string> nonValidees;
        using (var db = _fabrique.Ouvrir()) nonValidees = new ServiceExercice(db).FichesNonValidees(ExerciceChoisi.Id);
        var avertissement = nonValidees.Count == 0 ? ""
            : $"{Environment.NewLine}{Environment.NewLine}ATTENTION : {nonValidees.Count} fiche(s) non validée(s), figée(s) en l'état : {string.Join(", ", nonValidees)}.";
        if (!Dialogues.Confirmer($"Clôturer l'exercice {ExerciceChoisi.ExerciceN1} ? Les fiches seront figées et plus aucune saisie ne sera possible. "
            + "Cette opération ne peut pas être annulée." + avertissement)) return;
        var id = ExerciceChoisi.Id;
        int figees;
        using (var db = _fabrique.Ouvrir())
        {
            new ServiceExercice(db).Cloturer(id);
            figees = db.FichesFigees.Count(f => f.ExerciceId == id);
        }
        var n1 = ExerciceChoisi.ExerciceN1;
        ChargerExercices(id);
        Information = $"Exercice {n1} clôturé : {figees} fiche(s) figée(s).";
    });

    /// <summary>Administrateur : mois de référence de l'exécution et taux d'intéressement de l'exercice choisi (CI-15 : les fiches validées passent à revoir).</summary>
    [RelayCommand]
    private void EnregistrerParametres() => Executer(() =>
    {
        Information = null;
        if (ExerciceChoisi is null) throw new ErreurMetier("Choisissez d'abord un exercice.");
        if (!MoisReferencePossibles.Contains(MoisReference)) throw new ErreurMetier("Le mois de référence doit être mai (5) ou juin (6).");
        if (TauxInteressement is < 0m or > 100m) throw new ErreurMetier("Le taux d'intéressement doit être compris entre 0 et 100 %.");
        var id = ExerciceChoisi.Id;
        IReadOnlyList<string> aRevoir;
        ParametresExercice p;
        using (var db = _fabrique.Ouvrir())
        {
            p = db.Exercices.AsNoTracking().Single(x => x.Id == id).Parametres with
            {
                MoisReference = MoisReference, TauxInteressement = TauxInteressement / 100m,
            };
            aRevoir = new ServiceExercice(db).ModifierParametres(id, p);
        }
        ChargerExercices(id);
        Information = string.Create(Format.Fr, $"Paramètres de l'exercice {p.ExerciceN1} enregistrés : exécution au {p.FinMoisReference:dd/MM/yyyy}, intéressement {TauxInteressement:0.##} %.")
            + (aRevoir.Count == 0 ? "" : $" Fiches à revoir : {string.Join(", ", aRevoir)}.");
    });
}
