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

/// <summary>Choix de l'exercice et de l'EPN ; ouverture d'exercice, ajout, modification et suppression d'EPN.</summary>
public sealed partial class AccueilViewModel : ViewModelBase
{
    private readonly FabriqueContexte _fabrique;

    public AccueilViewModel(FabriqueContexte fabrique, IDialogues dialogues)
    {
        _fabrique = fabrique;
        Dialogues = dialogues;
        EstChefEquipe = fabrique.Session?.GereLePoste == true;
        ChargerExercices(null);
    }

    public IDialogues Dialogues { get; }
    /// <summary>Chef d'équipe : comptes, liste des EPN, clôture ; le chargé d'étude calcule ses EPN.</summary>
    public bool EstChefEquipe { get; }
    public string LibelleProfil => EstChefEquipe ? "Chef d'équipe" : "Chargé d'étude";

    /// <summary>Chargé d'étude : choisit dans le référentiel du poste les EPN qu'il prend en charge.</summary>
    public bool PeutPrendreEnCharge => !EstChefEquipe;

    /// <summary>Chargé d'étude : affiche tout le référentiel du poste au lieu de ses seuls EPN.</summary>
    [ObservableProperty] private bool _afficherToutLeReferentiel;

    partial void OnAfficherToutLeReferentielChanged(bool value) => ChargerEpns(EpnChoisi?.Id);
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
    [ObservableProperty] private string _nouveauCodeSigobe = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(EnModification), nameof(TitreFormulaire))] private Epn? _epnEnModification;

    [ObservableProperty] private string? _information;

    /// <summary>Récapitulatif, synthèse par ministère et cadrage de l'exercice choisi.</summary>
    [ObservableProperty] private SynthesesViewModel? _syntheses;

    /// <summary>Comparaison de l'exercice choisi avec un autre exercice.</summary>
    [ObservableProperty] private ComparaisonViewModel? _comparaison;

    /// <summary>Guide DCB : l'exécution N est arrêtée fin mai ou fin juin, puis portée sur 12 mois.</summary>
    public IReadOnlyList<int> MoisReferencePossibles { get; } = [5, 6];
    [ObservableProperty] private int _moisReference = 6;

    public bool EnModification => EpnEnModification is not null;
    public string TitreFormulaire => EpnEnModification is { } e ? $"Modifier l'EPN {e.Code}" : "Ajouter un EPN";

    partial void OnExerciceChoisiChanged(Exercice? value)
    {
        ChargerEpns();
        MoisReference = value?.Parametres.MoisReference ?? 6;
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
        var referentiels = new ServiceReferentiels(db);
        foreach (var e in AfficherToutLeReferentiel ? referentiels.EpnDuPoste(ExerciceChoisi.Id) : referentiels.EpnAccessibles(ExerciceChoisi.Id)) Epns.Add(e);
        EpnChoisi = Epns.FirstOrDefault(e => e.Id == choisir) ?? Epns.FirstOrDefault();
    }

    private void ViderFormulaire()
    {
        EpnEnModification = null;
        NouveauCode = NouveauSigle = NouveauNom = NouveauChargeEtude = NouveauCodeSigobe = "";
        NouveauType = TypeEpn.EPA;
    }

    /// <summary>Chargé d'étude : l'EPN choisi dans le référentiel entre dans son périmètre.</summary>
    [RelayCommand]
    private void PrendreEnCharge() => Executer(() =>
    {
        if (EpnChoisi is not { } e) throw new ErreurMetier("Choisissez l'EPN à prendre en charge.");
        using (var db = _fabrique.Ouvrir()) new ServiceReferentiels(db).PrendreEnCharge(e.Id);
        AfficherToutLeReferentiel = false;
        ChargerEpns(e.Id);
        Information = $"{e.Code} fait maintenant partie de vos EPN.";
    });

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
            id = new ServiceReferentiels(db).AjouterEpn(ExerciceChoisi.Id, NouveauCodeSection, NouveauLibelleSection, NouveauCode, NouveauSigle, NouveauNom, NouveauType, NouveauChargeEtude, NouveauCodeSigobe).Id;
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
        NouveauCodeSigobe = e.CodeSigobe ?? "";
        EpnEnModification = e;
    });

    [RelayCommand]
    private void EnregistrerModifications() => Executer(() =>
    {
        if (EpnEnModification is not { } e) throw new ErreurMetier("Aucun EPN en cours de modification.");
        using (var db = _fabrique.Ouvrir())
            new ServiceReferentiels(db).ModifierEpn(e.Id, NouveauCodeSection, NouveauLibelleSection, NouveauCode, NouveauSigle, NouveauNom, NouveauType, NouveauChargeEtude, NouveauCodeSigobe);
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

    /// <summary>charge ou remplace une grille indiciaire depuis un classeur (contrôle CI-02).</summary>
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

    /// <summary>reprend la liste des EPN du tableau récapitulatif (les EPN déjà saisis sont gardés).</summary>
    [RelayCommand]
    private void ImporterListeEpn() => Executer(() =>
    {
        Information = null;
        if (ExerciceChoisi is null) throw new ErreurMetier("Choisissez d'abord un exercice.");
        var chemin = Dialogues.ChoisirFichier("Référentiel des EPN ou tableau récapitulatif (*.xlsx)|*.xlsx;*.xlsm");
        if (chemin is null) return;
        byte[] contenu;
        try { contenu = File.ReadAllBytes(chemin); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ErreurMetier("Impossible de lire le fichier : il est peut-être ouvert dans un autre programme.");
        }
        (int Ajoutes, int Corriges, int Existants) r;
        using (var db = _fabrique.Ouvrir()) r = new ServiceImports(db).ImporterListeEpn(ExerciceChoisi.Id, Path.GetFileName(chemin), contenu);
        ChargerEpns(EpnChoisi?.Id);
        Information = $"Liste des EPN reprise : {r.Ajoutes} ajouté(s), {r.Corriges} corrigé(s), {r.Existants} déjà présent(s). D'autres EPN peuvent être ajoutés à la main.";
        if (PeutPrendreEnCharge) Information += " Cochez « Tout le référentiel », choisissez vos EPN et cliquez sur « Prendre en charge ».";
    });

    /// <summary>ADR-002 : remplace les données d'un EPN par celles d'un paquet reçu d'un autre poste, après confirmation.</summary>
    [RelayCommand]
    private void ImporterPaquet() => Executer(() =>
    {
        Information = null;
        // Consolidation chez le chef d'équipe : il reçoit d'un coup les paquets des EPN de son équipe ; le chargé d'étude, les retours du chef.
        var chemins = Dialogues.ChoisirFichiers("Fichiers reçus SIGEMAS (*.sgp;*.sgr)|*.sgp;*.sgr");
        if (chemins.Count == 0) return;
        var retours = chemins.Where(c => EstRetour(c)).ToList();
        var messages = retours.Select(IntegrerRetour).ToList();
        var paquetsChoisis = chemins.Except(retours).ToList();
        if (paquetsChoisis.Count > 0) ImporterPaquets(paquetsChoisis);
        if (messages.Count > 0) Information = string.Join(Environment.NewLine, messages.Append(Information).OfType<string>());
    });

    private static bool EstRetour(string chemin) => string.Equals(Path.GetExtension(chemin), ".sgr", StringComparison.OrdinalIgnoreCase);

    /// <summary>Fichier reçu par la messagerie et ouvert par un double-clic : paquet d'un EPN ou retour du chef d'équipe.</summary>
    public void OuvrirFichierRecu(string chemin) => Executer(() =>
    {
        Information = null;
        var extension = Path.GetExtension(chemin).ToLowerInvariant();
        if (extension == ".sgr") Information = IntegrerRetour(chemin);
        else if (extension == ".sgp") ImporterPaquets([chemin]);
        else throw new ErreurMetier("SIGEMAS n'ouvre que les paquets (.sgp) et les retours du chef d'équipe (.sgr).");
    });

    private static byte[] LireFichier(string chemin)
    {
        try { return File.ReadAllBytes(chemin); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ErreurMetier($"Impossible de lire {Path.GetFileName(chemin)} : il est peut-être ouvert dans un autre programme.");
        }
    }

    private string IntegrerRetour(string chemin)
    {
        var contenu = LireFichier(chemin);
        ResumeRetour r;
        using (var db = _fabrique.Ouvrir()) r = new ServiceRetours(db).Importer(contenu);
        ChargerExercices(ExerciceChoisi?.Id);
        return $"Retour du chef d'équipe {r.Emetteur} intégré : {r.Decisions} décision(s), {r.Epn} EPN.";
    }

    /// <summary>Chef d'équipe : prépare dans la messagerie le retour (décisions, cadrage, EPN affectés) au chargé d'étude de l'EPN choisi.</summary>
    [RelayCommand]
    private void EnvoyerRetour() => Executer(() =>
    {
        Information = null;
        if (!EstChefEquipe) throw new ErreurMetier("Action réservée au chef d'équipe.");
        if (ExerciceChoisi is null || EpnChoisi is null) throw new ErreurMetier("Choisissez un exercice et un EPN.");
        byte[] octets;
        ResumeRetour r;
        string nomChef;
        using (var db = _fabrique.Ouvrir())
        {
            (octets, r) = new ServiceRetours(db).Exporter(ExerciceChoisi.Id, EpnChoisi.Code);
            nomChef = db.Utilisateurs.AsNoTracking().Where(u => u.Id == _fabrique.Session!.UtilisateurId).Select(u => u.NomComplet).Single();
        }
        var a = r.CourrielDestinataire;
        if (a is null)
        {
            a = Dialogues.Demander($"Adresse de messagerie de {r.Destinataire} :");
            if (string.IsNullOrWhiteSpace(a)) return;
            using var db = _fabrique.Ouvrir();
            var id = db.Utilisateurs.AsNoTracking().Where(u => u.Identifiant == r.Destinataire).Select(u => u.Id).Single();
            new ServiceComptes(db).DefinirCourriel(id, a);
            a = a.Trim();
        }
        var corps = $"Bonjour,\n\nVeuillez trouver ci-joint le retour SIGEMAS de l'exercice {r.ExerciceN1} : "
            + $"{r.Decisions} décision(s) sur vos fiches, le cadrage et vos {r.Epn} EPN.\nEmpreinte SHA-256 : {r.Empreinte}\n\n"
            + "Pour l'intégrer, double-cliquez sur la pièce jointe (SIGEMAS, version chargé d'étude).\n\n" + nomChef;
        Messagerie.PreparerBrouillon(Dialogues, a, $"SIGEMAS · retour du chef d'équipe · exercice {r.ExerciceN1}", corps,
            ServiceRetours.NomFichier(r.Destinataire, r.ExerciceN1, DateTime.Now), octets);
        Information = Messagerie.Prepare(a);
    });

    private void ImporterPaquets(IReadOnlyList<string> chemins)
    {
        var paquets = new List<(byte[] Contenu, ResumePaquet Resume)>();
        foreach (var chemin in chemins)
        {
            var contenu = LireFichier(chemin);
            using var db = _fabrique.Ouvrir();
            paquets.Add((contenu, new ServicePaquets(db).Lire(contenu)));
        }
        string Decrire(ResumePaquet r) =>
            $"Paquet de {r.CodeEpn} ({r.Sigle}), exercice {r.ExerciceN1}, émis par {r.Emetteur} sur {r.Poste} le {r.LeUtc.ToLocalTime():dd/MM/yyyy à HH:mm} : "
            + $"{r.Agents} agent(s), {r.Mouvements} mouvement(s).{Environment.NewLine}Empreinte SHA-256 : {r.Empreinte}{Environment.NewLine}"
            + (r.DerniereModificationLocale is DateTime d && d > r.LeUtc
                ? $"ATTENTION : {r.CodeEpn} a été modifié sur ce poste le {d.ToLocalTime():dd/MM/yyyy à HH:mm}, après l'émission du paquet. Ces modifications seront perdues.{Environment.NewLine}"
                : "");
        var codes = string.Join(", ", paquets.Select(p => p.Resume.CodeEpn));
        var question = (paquets.Count == 1 ? "" : $"{paquets.Count} paquets à importer :{Environment.NewLine}{Environment.NewLine}")
            + string.Join(Environment.NewLine, paquets.Select(p => Decrire(p.Resume)))
            + Environment.NewLine
            + (paquets.Count == 1
                ? $"Les données de {codes} sur ce poste seront remplacées par celles du paquet. Continuer ?"
                : $"Les données de {codes} sur ce poste seront remplacées par celles des paquets. Continuer ?");
        if (!Dialogues.Confirmer(question)) return;
        var importes = new List<string>();
        try
        {
            foreach (var (contenu, r) in paquets)
            {
                using var db = _fabrique.Ouvrir();
                new ServicePaquets(db).Importer(contenu);
                importes.Add(r.CodeEpn);
            }
        }
        catch (ErreurMetier e) when (importes.Count > 0)
        {
            ChargerEpns(EpnChoisi?.Id);
            throw new ErreurMetier($"Importés : {string.Join(", ", importes)}. Arrêt sur le paquet suivant : {e.Message}");
        }
        ChargerEpns(EpnChoisi?.Id);
        Information = paquets.Count == 1
            ? $"Paquet de {paquets[0].Resume.CodeEpn} importé ({paquets[0].Resume.Mouvements} mouvement(s))."
            : $"{paquets.Count} paquets importés : {codes}.";
    }

    /// <summary>Chef d'équipe (RG-11, ADR-002) : clôture l'exercice choisi après confirmation ; les fiches sont figées.</summary>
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

    /// <summary>mois de référence de l'exécution de l'exercice choisi (CI-15 : les fiches validées passent à revoir).</summary>
    [RelayCommand]
    private void EnregistrerParametres() => Executer(() =>
    {
        Information = null;
        if (ExerciceChoisi is null) throw new ErreurMetier("Choisissez d'abord un exercice.");
        if (!MoisReferencePossibles.Contains(MoisReference)) throw new ErreurMetier("Le mois de référence doit être mai (5) ou juin (6).");
        var id = ExerciceChoisi.Id;
        IReadOnlyList<string> aRevoir;
        ParametresExercice p;
        using (var db = _fabrique.Ouvrir())
        {
            p = db.Exercices.AsNoTracking().Single(x => x.Id == id).Parametres with
            {
                MoisReference = MoisReference,
            };
            aRevoir = new ServiceExercice(db).ModifierParametres(id, p);
        }
        ChargerExercices(id);
        Information = string.Create(Format.Fr, $"Paramètres de l'exercice {p.ExerciceN1} enregistrés : exécution au {p.FinMoisReference:dd/MM/yyyy}.")
            + (aRevoir.Count == 0 ? "" : $" Fiches à revoir : {string.Join(", ", aRevoir)}.");
    });

    /// <summary>ouvre l'écran des comptes et affectations.</summary>
    public event Action? ComptesOuverts;

    [RelayCommand]
    private void OuvrirComptes() => Executer(() =>
    {
        if (!EstChefEquipe) throw new ErreurMetier("Action réservée au chef d'équipe.");
        ComptesOuverts?.Invoke();
    });
}
