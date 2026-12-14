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
    private readonly Edition _edition;

    public ConnexionViewModel(FabriqueContexte fabrique) : this(fabrique, EditionApplication.Courante) { }

    public ConnexionViewModel(FabriqueContexte fabrique, Edition edition)
    {
        _fabrique = fabrique;
        _edition = edition;
        Profils = EditionApplication.ProfilsAdmis(edition);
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

    /// <summary>Profils proposés au premier compte : ceux que cette édition accepte.</summary>
    public IReadOnlyList<Profil> Profils { get; }

    /// <summary>Vrai quand le premier compte peut choisir son profil (édition chef d'équipe).</summary>
    public bool ChoixDuProfil => Profils.Count > 1;

    [RelayCommand]
    private void Connecter() => Executer(() =>
    {
        using var db = _fabrique.Ouvrir();
        var session = new ServiceComptes(db).Connecter(Identifiant, MotDePasse, Environment.MachineName);
        MotDePasse = "";
        if (!Profils.Contains(session.Profil))
            throw new ErreurMetier("Ce compte est un compte de chef d'équipe : utilisez la version chef d'équipe de SIGEMAS.");
        _fabrique.Session = session;
        Connecte?.Invoke(session);
    });

    [RelayCommand]
    private void CreerPremierCompte() => Executer(() =>
    {
        if (MotDePasse != Confirmation) throw new ErreurMetier("Les deux mots de passe diffèrent.");
        if (!Profils.Contains(ProfilChoisi)) throw new ErreurMetier("Cette version de SIGEMAS est réservée aux chargés d'étude.");
        using (var db = _fabrique.Ouvrir()) new ServiceComptes(db).CreerPremierCompte(Identifiant, NomComplet, ProfilChoisi, MotDePasse);
        PremierLancement = false;
        Confirmation = "";
        Connecter();
    });
}
