using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sigemas.Donnees.Entites;

namespace Sigemas.Presentation.ViewModels;

/// <summary>Rubrique affichée, pour marquer l'entrée active de la barre de navigation.</summary>
public enum Rubrique { Connexion, Accueil, Comptes, Epn }

/// <summary>Navigation : connexion → accueil → espace de travail d'un EPN.</summary>
public sealed partial class PrincipalViewModel : ObservableObject
{
    private readonly FabriqueContexte _fabrique;
    private readonly IDialogues _dialogues;

    /// <summary>Fichier reçu (paquet ou retour) ouvert par un double-clic : intégré dès la connexion.</summary>
    private string? _fichierRecu;

    public PrincipalViewModel(FabriqueContexte fabrique, IDialogues dialogues, string? fichierRecu = null)
    {
        _fabrique = fabrique;
        _dialogues = dialogues;
        _fichierRecu = fichierRecu;
        AllerConnexion();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EstConnecte), nameof(Utilisateur), nameof(LibelleProfil), nameof(EstChefEquipe), nameof(Rubrique), nameof(EpnOuvert))]
    [NotifyCanExecuteChangedFor(nameof(OuvrirComptesCommand))]
    private object? _courant;

    public bool EstConnecte => Courant is not ConnexionViewModel && _fabrique.Session is not null;
    public string Utilisateur => _fabrique.Session?.Identifiant ?? "";
    public bool EstChefEquipe => _fabrique.Session?.GereLePoste == true;
    public string LibelleProfil => !EstConnecte ? "" : EstChefEquipe ? "Chef d'équipe" : "Chargé d'étude";

    public Rubrique Rubrique => Courant switch
    {
        AccueilViewModel => Rubrique.Accueil,
#if !EDITION_CHARGE_ETUDE
        ComptesViewModel => Rubrique.Comptes,
#endif
        EspaceEpnViewModel => Rubrique.Epn,
        _ => Rubrique.Connexion,
    };

    /// <summary>EPN ouvert (code et sigle), affiché dans la barre ; null hors espace EPN.</summary>
    public string? EpnOuvert => (Courant as EspaceEpnViewModel)?.Libelle;

    private void AllerConnexion()
    {
        _fabrique.Session = null;
        var vm = new ConnexionViewModel(_fabrique);
        vm.Connecte += _ => AllerAccueil();
        Courant = vm;
    }

    [RelayCommand]
    private void AllerAccueil()
    {
        var vm = new AccueilViewModel(_fabrique, _dialogues);
        vm.EpnOuvert += (c, e) => Courant = new EspaceEpnViewModel(_fabrique, _dialogues, c, e, AllerAccueil);
        vm.ComptesOuverts += OuvrirComptes;
        Courant = vm;
        if (_fichierRecu is { } f)
        {
            _fichierRecu = null;
            vm.OuvrirFichierRecu(f);
        }
    }

    [RelayCommand(CanExecute = nameof(EstChefEquipe))]
    private void OuvrirComptes()
    {
        if (!EstChefEquipe) return;
#if !EDITION_CHARGE_ETUDE
        Courant = new ComptesViewModel(_fabrique, _dialogues, AllerAccueil);
#endif
    }

    [RelayCommand]
    private void Deconnecter() => AllerConnexion();
}

/// <summary>Espace de travail d'un EPN : onglets agents, mouvements et fiche.</summary>
public sealed partial class EspaceEpnViewModel(FabriqueContexte fabrique, IDialogues dialogues, Exercice exercice, Epn epn, Action retour)
    : ObservableObject
{
    public string Titre { get; } = $"{epn.Code} · {epn.Nom} · exercice {exercice.ExerciceN1}";
    public string Libelle { get; } = epn.Sigle == epn.Code ? epn.Code : $"{epn.Code} · {epn.Sigle}";
    public string NomEpn { get; } = epn.Nom;
    public int ExerciceN1 { get; } = exercice.ExerciceN1;
    public FabriqueContexte Fabrique { get; } = fabrique;
    public IDialogues Dialogues { get; } = dialogues;
    public int ExerciceId { get; } = exercice.Id;
    public int EpnId { get; } = epn.Id;

    public AgentsViewModel Agents => field ??= new AgentsViewModel(Fabrique, ExerciceId, EpnId);
    public MouvementsViewModel Mouvements => field ??= new MouvementsViewModel(Fabrique, Dialogues, ExerciceId, EpnId);
    public FicheViewModel Fiche => field ??= new FicheViewModel(Fabrique, Dialogues, ExerciceId, EpnId);
    public ImportViewModel Imports => field ??= new ImportViewModel(Fabrique, Dialogues, ExerciceId, EpnId);

    /// <summary>Onglet affiché (0 agents, 1 mouvements, 2 fiche, 3 imports) : chaque onglet relit ce que les autres ont pu changer.</summary>
    [ObservableProperty] private int _onglet;

    partial void OnOngletChanged(int value)
    {
        if (value == 1) Mouvements.RafraichirAgents();
        if (value == 2) Fiche.ActualiserCommand.Execute(null);
    }

    [RelayCommand]
    private void Retour() => retour();
}
