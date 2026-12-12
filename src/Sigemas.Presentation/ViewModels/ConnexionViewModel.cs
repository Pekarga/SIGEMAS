using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;

namespace Sigemas.Presentation.ViewModels;

/// <summary>Connexion, ou création du premier compte du poste (chargé d'étude ou chef d'équipe) quand la base est vide.</summary>
public sealed partial class ConnexionViewModel : ViewModelBase
{
    private readonly FabriqueContexte _fabrique;

    public ConnexionViewModel(FabriqueContexte fabrique)
    {
        _fabrique = fabrique;
        using var db = fabrique.Ouvrir();
        PremierLancement = !db.Utilisateurs.Any();
    }

    public event Action<Session>? Connecte;

    [ObservableProperty] private bool _premierLancement;
    [ObservableProperty] private string _identifiant = "";
    [ObservableProperty] private string _motDePasse = "";
    [ObservableProperty] private string _nomComplet = "";
    [ObservableProperty] private string _confirmation = "";
    [ObservableProperty] private Profil _profilChoisi = Profil.ChargeEtude;

    public IReadOnlyList<Profil> Profils { get; } = Enum.GetValues<Profil>();

    [RelayCommand]
    private void Connecter() => Executer(() =>
    {
        using var db = _fabrique.Ouvrir();
        var session = new ServiceComptes(db).Connecter(Identifiant, MotDePasse, Environment.MachineName);
        MotDePasse = "";
        _fabrique.Session = session;
        Connecte?.Invoke(session);
    });

    [RelayCommand]
    private void CreerPremierCompte() => Executer(() =>
    {
        if (MotDePasse != Confirmation) throw new ErreurMetier("Les deux mots de passe diffèrent.");
        using (var db = _fabrique.Ouvrir()) new ServiceComptes(db).CreerPremierCompte(Identifiant, NomComplet, ProfilChoisi, MotDePasse);
        PremierLancement = false;
        Confirmation = "";
        Connecter();
    });
}
