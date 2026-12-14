using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Echanges;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Services;
using Sigemas.Etats;
using Sigemas.Noyau;
using Sigemas.Noyau.Controles;
using Sigemas.Noyau.Fiches;

namespace Sigemas.Presentation.ViewModels;

/// <summary>Anomalie de contrôle avec sa justification éventuelle.</summary>
public sealed record AlerteAffichee(Anomalie Anomalie, string? Commentaire);

/// <summary>
/// Fiche budgétaire de l'EPN : budget par compte, compléments (historique, évènements, commentaire), alertes à justifier,
/// validation et réouverture (CI-13 à CI-15), exports Excel et PDF.
/// </summary>
public sealed partial class FicheViewModel : ViewModelBase
{
    private readonly FabriqueContexte _fabrique;
    private readonly IDialogues _dialogues;
    private readonly int _exerciceId;
    private readonly int _epnId;
    private readonly string _codeEpn;
    private readonly int _exerciceN1;

    public FicheViewModel(FabriqueContexte fabrique, IDialogues dialogues, int exerciceId, int epnId)
    {
        (_fabrique, _dialogues, _exerciceId, _epnId) = (fabrique, dialogues, exerciceId, epnId);
        using (var db = fabrique.Ouvrir())
        {
            _codeEpn = db.Epns.AsNoTracking().Where(e => e.Id == epnId).Select(e => e.Code).Single();
            _exerciceN1 = db.Exercices.AsNoTracking().Where(x => x.Id == exerciceId).Select(x => x.ExerciceN1).Single();
            PeutValider = fabrique.Session?.PeutValider(_codeEpn) == true;
        }
        for (var a = _exerciceN1 - 6; a <= _exerciceN1 - 2; a++) Historique.Add(new LigneHistorique(a));
        // Les compléments d'abord : une fiche incalculable doit laisser son message d'erreur affiché.
        Executer(ChargerComplements);
        Executer(Charger);
    }

    public bool PeutValider { get; }

    /// <summary>Chargé d'étude : envoie le paquet de l'EPN à son chef d'équipe par la messagerie.</summary>
    public bool PeutEnvoyerAuChef => !PeutValider;

    /// <summary>Ajustements et observations : chef d'équipe seulement (§2).</summary>
    public bool PeutAjuster => PeutValider;
    public ObservableCollection<LigneHistorique> Historique { get; } = [];

    [ObservableProperty] private LigneFiche? _ligneChoisie;
    [ObservableProperty] private string _budgetVote = "";
    [ObservableProperty] private string _budgetActuel = "";
    [ObservableProperty] private string _budgetExecution = "";
    [ObservableProperty] private string _budgetDemande = "";
    [ObservableProperty] private string _budgetAjustement = "";
    [ObservableProperty] private string _budgetObservation = "";
    [ObservableProperty] private string _evenements = "";
    [ObservableProperty] private string _commentaire = "";
    [ObservableProperty] private string _priseEnCompte = "";
    [ObservableProperty] private string? _information;

    /// <summary>Poste du chargé d'étude : dernière décision du chef d'équipe reçue pour cette fiche, ou null.</summary>
    [ObservableProperty] private string? _decisionChef;

    partial void OnLigneChoisieChanged(LigneFiche? value)
    {
        BudgetVote = value is null ? "" : Format.MontantEditable(value.Vote);
        BudgetActuel = value is null ? "" : Format.MontantEditable(value.Actuel);
        BudgetExecution = value is null ? "" : Format.MontantEditable(value.Execution);
        BudgetDemande = value is null ? "" : Format.MontantEditable(value.Demande);
        BudgetAjustement = value is null ? "" : Format.MontantEditable(value.Ajustement);
        BudgetObservation = value?.Observation ?? "";
    }
    public ObservableCollection<LigneFiche> Lignes { get; } = [];
    public ObservableCollection<AlerteAffichee> Alertes { get; } = [];

    [ObservableProperty] private TotalFiche? _total;
    [ObservableProperty] private string _statutFiche = "";
    [ObservableProperty] private AlerteAffichee? _alerteChoisie;

    private void Charger()
    {
        using var db = _fabrique.Ouvrir();
        var r = new ServiceFiche(db).Calculer(_exerciceId, _epnId);
        var choisie = LigneChoisie?.Compte.Cle;
        Lignes.Clear();
        foreach (var l in r.Fiche.Lignes) Lignes.Add(l);
        LigneChoisie = Lignes.FirstOrDefault(l => l.Compte.Cle == choisie);
        Total = r.Fiche.TotalGeneral;

        var commentaires = db.CommentairesAlerte.AsNoTracking()
            .Where(c => c.ExerciceId == _exerciceId && c.EpnId == _epnId).ToList()
            .ToDictionary(c => (c.Code, c.Cle), c => c.Texte);
        Alertes.Clear();
        foreach (var a in new ServiceControles(db).ControlerFiche(_exerciceId, _epnId))
            Alertes.Add(new AlerteAffichee(a, commentaires.GetValueOrDefault((a.Code, a.Cle))));

        DecisionChef = db.DecisionsChef.AsNoTracking().Where(d => d.ExerciceId == _exerciceId && d.CodeEpn == _codeEpn).AsEnumerable()
            .Select(d => $"Décision du chef d'équipe : fiche {(d.Statut == Donnees.Entites.StatutFiche.Validee ? "validée" : "à revoir")} "
                + $"(version {d.NumeroVersion} du {d.Le:dd/MM/yyyy}, {d.Par})." + (string.IsNullOrWhiteSpace(d.Motif) ? "" : $" Motif : {d.Motif}"))
            .SingleOrDefault();

        var v = new ServiceValidation(db).DerniereVersion(_exerciceId, _epnId);
        StatutFiche = v?.Statut switch
        {
            null => "Non validée",
            Donnees.Entites.StatutFiche.Validee => $"Validée (version {v.Numero})",
            Donnees.Entites.StatutFiche.Rouverte => "Rouverte",
            _ => "À revoir",
        };
    }

    [RelayCommand]
    private void Actualiser() => Executer(Charger);

    [RelayCommand]
    private void Commenter() => Executer(() =>
    {
        var a = AlerteChoisie?.Anomalie ?? throw new ErreurMetier("Choisissez d'abord une alerte.");
        var texte = _dialogues.Demander($"Justification de l'alerte {a.Code} :\n{a.Message}");
        if (texte is null) return;
        using (var db = _fabrique.Ouvrir()) new ServiceValidation(db).Commenter(_exerciceId, _epnId, a.Code, a.Cle, texte);
        Charger();
    });

    [RelayCommand]
    private void Valider() => Executer(() =>
    {
        using (var db = _fabrique.Ouvrir()) new ServiceValidation(db).Valider(_exerciceId, _epnId);
        Charger();
    });

    [RelayCommand]
    private void Rouvrir() => Executer(() =>
    {
        var motif = _dialogues.Demander("Motif de la réouverture (obligatoire) :");
        if (motif is null) return;
        using (var db = _fabrique.Ouvrir()) new ServiceValidation(db).Rouvrir(_exerciceId, _epnId, motif);
        Charger();
    });

    private void ChargerComplements()
    {
        using var db = _fabrique.Ouvrir();
        var (historique, complement) = new ServiceBudget(db).Complements(_exerciceId, _epnId);
        foreach (var ligne in Historique)
        {
            var h = historique.SingleOrDefault(x => x.Annee == ligne.Annee);
            ligne.BudgetFinal = h is null ? "" : Format.MontantEditable(h.BudgetFinal);
            ligne.Execution = h is null ? "" : Format.MontantEditable(h.Execution);
        }
        Evenements = complement?.Evenements ?? "";
        Commentaire = complement?.Commentaire ?? "";
        PriseEnCompte = complement?.PriseEnCompte ?? "";
    }

    private static decimal MontantOuZero(string texte, string libelle)
        => string.IsNullOrWhiteSpace(texte) ? 0m : Format.ExigerMontant(texte, libelle);

    [RelayCommand]
    private void EnregistrerBudget() => Executer(() =>
    {
        var l = LigneChoisie ?? throw new ErreurMetier("Choisissez d'abord un compte dans la fiche.");
        var vote = MontantOuZero(BudgetVote, "Budget voté");
        var actuel = MontantOuZero(BudgetActuel, "Budget actuel");
        var execution = MontantOuZero(BudgetExecution, "Exécution");
        var demande = MontantOuZero(BudgetDemande, "Demande de l'EPN");
        var ajustement = MontantOuZero(BudgetAjustement, "Ajustement");
        using (var db = _fabrique.Ouvrir())
            new ServiceBudget(db).EnregistrerLigne(_exerciceId, _epnId, l.Compte.Cle, vote, actuel, execution, demande, ajustement, BudgetObservation);
        Charger();
    });

    /// <summary>Le projet retenu part du projet de l'EPN : l'ajustement de chaque compte demandé comble l'écart.</summary>
    [RelayCommand]
    private void PartirDuProjetEpn() => Executer(() =>
    {
        Information = null;
        if (!_dialogues.Confirmer("Partir du projet de l'EPN ? Pour chaque compte où l'EPN a fait une demande, l'ajustement sera recalculé pour que le projet retenu égale cette demande. Vous pourrez ensuite corriger compte par compte."))
            return;
        int n;
        using (var db = _fabrique.Ouvrir())
            n = new ServiceBudget(db).ReprendreProjetEpn(_exerciceId, _epnId);
        Charger();
        Information = $"Projet de l'EPN repris sur {n} compte(s).";
    });

    [RelayCommand]
    private void EnregistrerComplements() => Executer(() =>
    {
        var annees = new List<(int, decimal, decimal)>();
        foreach (var h in Historique.Where(h => !string.IsNullOrWhiteSpace(h.BudgetFinal) || !string.IsNullOrWhiteSpace(h.Execution)))
            annees.Add((h.Annee, MontantOuZero(h.BudgetFinal, $"Budget final {h.Annee}"), MontantOuZero(h.Execution, $"Exécution {h.Annee}")));
        using (var db = _fabrique.Ouvrir())
        {
            var s = new ServiceBudget(db);
            s.EnregistrerHistorique(_exerciceId, _epnId, annees);
            s.EnregistrerComplement(_exerciceId, _epnId, Evenements, Commentaire, PriseEnCompte);
        }
        ChargerComplements();
    });

    [RelayCommand]
    private void ExporterExcel() => Exporter("Classeur Excel (*.xlsx)|*.xlsx", "xlsx", FicheExcel.Ecrire);

    [RelayCommand]
    private void ExporterPdf() => Exporter("Document PDF (*.pdf)|*.pdf", "pdf", FichePdf.Ecrire);

    private void Exporter(string filtre, string extension, Action<EtatFiche, Stream> ecrire) => Executer(() =>
    {
        Information = null;
        var chemin = _dialogues.ChoisirEmplacement(filtre, NomsFichiers.Fiche(_codeEpn, _exerciceN1, extension));
        if (chemin is null) return;
        using var db = _fabrique.Ouvrir();
        var service = new ServiceEtats(db);
        var contenu = new MemoryStream();
        ecrire(service.Fiche(_exerciceId, _epnId), contenu);
        try
        {
            File.WriteAllBytes(chemin, contenu.ToArray());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ErreurMetier("Impossible d'écrire le fichier : il est peut-être ouvert dans un autre programme.");
        }
        service.JournaliserExport(_exerciceId, _epnId, chemin);
        Information = $"Fiche exportée : {chemin}";
    });

    /// <summary>M9 : courrier de mesures nouvelles en Word, pour signature.</summary>
    [RelayCommand]
    private void ExporterCourrier() => Executer(() =>
    {
        Information = null;
        var chemin = _dialogues.ChoisirEmplacement("Document Word (*.docx)|*.docx", NomsFichiers.Courrier(_codeEpn, _exerciceN1));
        if (chemin is null) return;
        using var db = _fabrique.Ouvrir();
        var service = new ServiceEtats(db);
        var contenu = new MemoryStream();
        CourrierWord.Ecrire(service.Courrier(_exerciceId, _epnId), contenu);
        Ecrire(chemin, contenu.ToArray());
        service.JournaliserExport(_exerciceId, _epnId, chemin);
        Information = $"Courrier enregistré : {chemin}";
    });

    /// <summary>Messagerie : prépare dans Outlook un message au chef d'équipe avec le paquet de l'EPN en pièce jointe.</summary>
    [RelayCommand]
    private void EnvoyerAuChef() => Executer(() =>
    {
        Information = null;
        string? a;
        string nom;
        using (var db = _fabrique.Ouvrir())
        {
            var moi = db.Utilisateurs.AsNoTracking().Single(u => u.Id == _fabrique.Session!.UtilisateurId);
            (a, nom) = (moi.CourrielChef, moi.NomComplet);
            if (a is null)
            {
                a = _dialogues.Demander("Adresse de messagerie de votre chef d'équipe :");
                if (string.IsNullOrWhiteSpace(a)) return;
                new ServiceComptes(db).DefinirCourrielChef(a);
                a = a.Trim();
            }
        }
        byte[] octets;
        ResumePaquet r;
        using (var db = _fabrique.Ouvrir()) (octets, r) = new ServicePaquets(db).Exporter(_exerciceId, _epnId);
        var fichier = ServicePaquets.NomFichier(_codeEpn, _exerciceN1, DateTime.Now);
        var corps = $"Bonjour,\n\nVeuillez trouver ci-joint le paquet SIGEMAS de l'EPN {r.CodeEpn} ({r.Sigle}) pour l'exercice {r.ExerciceN1} : "
            + $"{r.Agents} agent(s), {r.Mouvements} mouvement(s).\nEmpreinte SHA-256 : {r.Empreinte}\n\n"
            + "Pour l'intégrer, double-cliquez sur la pièce jointe (SIGEMAS, version chef d'équipe).\n\n" + nom;
        Messagerie.PreparerBrouillon(_dialogues, a, $"SIGEMAS · paquet {r.CodeEpn} · exercice {r.ExerciceN1}", corps, fichier, octets);
        Information = Messagerie.Prepare(a);
    });

    /// <summary>ADR-002 : paquet d'échange de l'EPN, à transmettre au poste qui consolide.</summary>
    [RelayCommand]
    private void ExporterPaquet() => Executer(() =>
    {
        Information = null;
        var chemin = _dialogues.ChoisirEmplacement("Paquet SIGEMAS (*.sgp)|*.sgp", ServicePaquets.NomFichier(_codeEpn, _exerciceN1, DateTime.Now));
        if (chemin is null) return;
        using var db = _fabrique.Ouvrir();
        var (octets, resume) = new ServicePaquets(db).Exporter(_exerciceId, _epnId);
        Ecrire(chemin, octets);
        Information = $"Paquet enregistré : {chemin} ({resume.Agents} agent(s), {resume.Mouvements} mouvement(s)). Empreinte SHA-256 : {resume.Empreinte}";
    });

    private static void Ecrire(string chemin, byte[] octets)
    {
        try
        {
            File.WriteAllBytes(chemin, octets);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ErreurMetier("Impossible d'écrire le fichier : il est peut-être ouvert dans un autre programme.");
        }
    }
}
