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
        vm.ComptesOuverts += () => Courant = new ComptesViewModel(_fabrique, _dialogues, AllerAccueil);
        Courant = vm;
    }

    [RelayCommand]
    private void Deconnecter() => AllerConnexion();
}

/// <summary>Espace de travail d'un EPN : onglets agents, mouvements et fiche.</summary>
public sealed partial class EspaceEpnViewModel(FabriqueContexte fabrique, IDialogues dialogues, Exercice exercice, Epn epn, Action retour)
    : ObservableObject
{
    public string Titre { get; } = $"{epn.Code} · {epn.Nom} · exercice {exercice.ExerciceN1}";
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
