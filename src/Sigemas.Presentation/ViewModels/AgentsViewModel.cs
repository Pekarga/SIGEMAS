using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;

namespace Sigemas.Presentation.ViewModels;

/// <summary>Indemnité mensuelle en cours de saisie (montant gardé en texte jusqu'à l'enregistrement).</summary>
public sealed partial class LigneIndemnite : ObservableObject
{
    [ObservableProperty] private string _code = "";
    [ObservableProperty] private string _montant = "";
}

/// <summary>M3 : liste et fiche des agents d'un EPN.</summary>
public sealed partial class AgentsViewModel : ViewModelBase
{
    private readonly FabriqueContexte _fabrique;
    private readonly int _exerciceId;
    private readonly int _epnId;
    private int _idEnCours;

    public AgentsViewModel(FabriqueContexte fabrique, int exerciceId, int epnId)
    {
        (_fabrique, _exerciceId, _epnId) = (fabrique, exerciceId, epnId);
        Charger(null);
    }

    public ObservableCollection<Agent> Agents { get; } = [];
    public ObservableCollection<LigneIndemnite> Indemnites { get; } = [];
    public IReadOnlyList<Categorie> Categories { get; } = Enum.GetValues<Categorie>();

    [ObservableProperty] private Agent? _agentChoisi;
    [ObservableProperty] private string _matricule = "";
    [ObservableProperty] private string _nom = "";
    [ObservableProperty] private string _emploi = "";
    [ObservableProperty] private Categorie _categorie;
    [ObservableProperty] private string _indice = "";
    [ObservableProperty] private string _soldeBase = "";
    [ObservableProperty] private string _its = "";
    [ObservableProperty] private string _brutImposable = "";

    private void Charger(int? choisir)
    {
        using var db = _fabrique.Ouvrir();
        Agents.Clear();
        foreach (var a in new ServiceAgents(db).Lister(_epnId)) Agents.Add(a);
        AgentChoisi = Agents.FirstOrDefault(a => a.Id == choisir);
    }

    partial void OnAgentChoisiChanged(Agent? value)
    {
        if (value is null) return;
        _idEnCours = value.Id;
        (Matricule, Nom, Emploi, Categorie) = (value.Matricule, value.Nom, value.Emploi ?? "", value.Categorie);
        Indice = value.Indice.ToString(Format.Fr);
        (SoldeBase, Its, BrutImposable) = (Format.MontantEditable(value.SoldeBase), Format.MontantEditable(value.Its), Format.MontantEditable(value.BrutImposable));
        Indemnites.Clear();
        foreach (var i in value.Indemnites) Indemnites.Add(new LigneIndemnite { Code = i.CodeCompte, Montant = Format.MontantEditable(i.Montant) });
    }

    [RelayCommand]
    private void Nouveau()
    {
        AgentChoisi = null;
        _idEnCours = 0;
        Matricule = Nom = Emploi = Indice = SoldeBase = Its = BrutImposable = "";
        Categorie = Categorie.A;
        Indemnites.Clear();
        Erreur = null;
    }

    [RelayCommand]
    private void AjouterIndemnite() => Indemnites.Add(new LigneIndemnite());

    [RelayCommand]
    private void RetirerIndemnite(LigneIndemnite? ligne)
    {
        if (ligne is not null) Indemnites.Remove(ligne);
    }

    [RelayCommand]
    private void Enregistrer() => Executer(() =>
    {
        if (!int.TryParse(Indice.Trim(), out var indice)) throw new ErreurMetier($"Indice illisible : {Indice}");
        var agent = new Agent
        {
            Id = _idEnCours, ExerciceId = _exerciceId, EpnId = _epnId, Matricule = Matricule, Nom = Nom, Emploi = Emploi,
            Categorie = Categorie, Indice = indice,
            SoldeBase = Format.ExigerMontant(SoldeBase, "Solde de base"),
            Its = Format.ExigerMontant(Its, "ITS"),
            BrutImposable = Format.ExigerMontant(BrutImposable, "Brut imposable"),
            Indemnites = Indemnites.Select(i => new IndemniteMensuelle(i.Code.Trim(),
                Format.ExigerMontant(i.Montant, $"Indemnité {i.Code}"))).ToList(),
        };
        int id;
        using (var db = _fabrique.Ouvrir()) id = new ServiceAgents(db).Enregistrer(agent).Id;
        Charger(id);
    });
}
