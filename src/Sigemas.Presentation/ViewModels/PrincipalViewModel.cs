using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sigemas.Donnees.Entites;

namespace Sigemas.Presentation.ViewModels;

/// <summary>Navigation : connexion → accueil → espace de travail d'un EPN.</summary>
public sealed partial class PrincipalViewModel : ObservableObject
{
    private readonly FabriqueContexte _fabrique;
    private readonly IDialogues _dialogues;

    public PrincipalViewModel(FabriqueContexte fabrique, IDialogues dialogues)
    {
        _fabrique = fabrique;
        _dialogues = dialogues;
        AllerConnexion();
    }

    [ObservableProperty] private object? _courant;

    private void AllerConnexion()
    {
        _fabrique.Session = null;
        var vm = new ConnexionViewModel(_fabrique);
        vm.Connecte += _ => AllerAccueil();
        Courant = vm;
    }

    private void AllerAccueil()
    {
        var vm = new AccueilViewModel(_fabrique, _dialogues);
        vm.EpnOuvert += (c, e) => Courant = new EspaceEpnViewModel(_fabrique, _dialogues, c, e, AllerAccueil);
        Courant = vm;
    }

    [RelayCommand]
    private void Deconnecter() => AllerConnexion();
}

/// <summary>Espace de travail d'un EPN : onglets agents, mouvements et fiche.</summary>
public sealed partial class EspaceEpnViewModel(FabriqueContexte fabrique, IDialogues dialogues, Campagne campagne, Epn epn, Action retour)
    : ObservableObject
{
    public string Titre { get; } = $"{epn.Code} · {epn.Nom} · campagne {campagne.ExerciceN1}";
    public FabriqueContexte Fabrique { get; } = fabrique;
    public IDialogues Dialogues { get; } = dialogues;
    public int CampagneId { get; } = campagne.Id;
    public int EpnId { get; } = epn.Id;

    public AgentsViewModel Agents => field ??= new AgentsViewModel(Fabrique, CampagneId, EpnId);
    public MouvementsViewModel Mouvements => field ??= new MouvementsViewModel(Fabrique, Dialogues, CampagneId, EpnId);
    public FicheViewModel Fiche => field ??= new FicheViewModel(Fabrique, Dialogues, CampagneId, EpnId);

    /// <summary>Onglet affiché (0 agents, 1 mouvements, 2 fiche) : chaque onglet relit ce que les autres ont pu changer.</summary>
    [ObservableProperty] private int _onglet;

    partial void OnOngletChanged(int value)
    {
        if (value == 1) Mouvements.RafraichirAgents();
        if (value == 2) Fiche.ActualiserCommand.Execute(null);
    }

    [RelayCommand]
    private void Retour() => retour();
}
