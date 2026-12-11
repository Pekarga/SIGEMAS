using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;

namespace Sigemas.Presentation.ViewModels;

/// <summary>Choix de la campagne et de l'EPN ; ouverture de campagne et ajout d'EPN pour l'administrateur.</summary>
public sealed partial class AccueilViewModel : ViewModelBase
{
    private readonly FabriqueContexte _fabrique;

    public AccueilViewModel(FabriqueContexte fabrique, IDialogues dialogues)
    {
        _fabrique = fabrique;
        Dialogues = dialogues;
        EstAdministrateur = fabrique.Session?.PeutAdministrer == true;
        ChargerCampagnes(null);
    }

    public IDialogues Dialogues { get; }
    public bool EstAdministrateur { get; }
    public string Utilisateur => _fabrique.Session?.Identifiant ?? "";
    public ObservableCollection<Campagne> Campagnes { get; } = [];
    public ObservableCollection<Epn> Epns { get; } = [];
    public IReadOnlyList<TypeEpn> TypesEpn { get; } = Enum.GetValues<TypeEpn>();

    public event Action<Campagne, Epn>? EpnOuvert;

    [ObservableProperty] private Campagne? _campagneChoisie;
    [ObservableProperty] private Epn? _epnChoisi;
    [ObservableProperty] private string _nouveauCodeSection = "";
    [ObservableProperty] private string _nouveauLibelleSection = "";
    [ObservableProperty] private string _nouveauCode = "";
    [ObservableProperty] private string _nouveauSigle = "";
    [ObservableProperty] private string _nouveauNom = "";
    [ObservableProperty] private TypeEpn _nouveauType = TypeEpn.EPA;

    partial void OnCampagneChoisieChanged(Campagne? value) => ChargerEpns();

    private void ChargerCampagnes(int? choisir)
    {
        using var db = _fabrique.Ouvrir();
        Campagnes.Clear();
        foreach (var c in new ServiceReferentiels(db).Campagnes()) Campagnes.Add(c);
        CampagneChoisie = Campagnes.FirstOrDefault(c => c.Id == choisir) ?? Campagnes.FirstOrDefault();
    }

    private void ChargerEpns()
    {
        Epns.Clear();
        if (CampagneChoisie is null) return;
        using var db = _fabrique.Ouvrir();
        foreach (var e in new ServiceReferentiels(db).EpnAccessibles(CampagneChoisie.Id)) Epns.Add(e);
        EpnChoisi = Epns.FirstOrDefault();
    }

    [RelayCommand]
    private void OuvrirCampagne() => Executer(() =>
    {
        var exercice = Campagnes.Count > 0 ? Campagnes.Max(c => c.ExerciceN1) + 1 : DateTime.Today.Year + 1;
        int id;
        using (var db = _fabrique.Ouvrir()) id = new ServiceCampagne(db).Ouvrir(exercice).Id;
        ChargerCampagnes(id);
    });

    [RelayCommand]
    private void AjouterEpn() => Executer(() =>
    {
        if (CampagneChoisie is null) throw new ErreurMetier("Choisissez d'abord une campagne.");
        using (var db = _fabrique.Ouvrir())
            new ServiceReferentiels(db).AjouterEpn(CampagneChoisie.Id, NouveauCodeSection, NouveauLibelleSection, NouveauCode, NouveauSigle, NouveauNom, NouveauType);
        NouveauCode = NouveauSigle = NouveauNom = "";
        ChargerEpns();
    });

    [RelayCommand]
    private void OuvrirEpn() => Executer(() =>
    {
        if (CampagneChoisie is null || EpnChoisi is null) throw new ErreurMetier("Choisissez une campagne et un EPN.");
        EpnOuvert?.Invoke(CampagneChoisie, EpnChoisi);
    });
}
