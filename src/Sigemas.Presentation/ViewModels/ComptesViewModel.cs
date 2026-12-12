using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;

namespace Sigemas.Presentation.ViewModels;

/// <summary>
/// Administrateur : comptes du poste (chargés d'étude, chefs d'équipe), rattachement au chef d'équipe et affectation des EPN.
/// Le chef d'équipe consolide sur son poste les EPN de son équipe (en moyenne 4 par chargé d'étude).
/// </summary>
public sealed partial class ComptesViewModel : ViewModelBase
{
    private readonly FabriqueContexte _fabrique;
    private readonly Action _retour;

    public ComptesViewModel(FabriqueContexte fabrique, IDialogues dialogues, Action retour)
    {
        _fabrique = fabrique;
        Dialogues = dialogues;
        _retour = retour;
        Executer(() => Charger(null));
    }

    public IDialogues Dialogues { get; }
    public ObservableCollection<LigneRevueAcces> Comptes { get; } = [];
    public ObservableCollection<LigneRevueAcces> Chefs { get; } = [];
    public IReadOnlyList<Profil> Profils { get; } = Enum.GetValues<Profil>();

    /// <summary>Codes des EPN connus sur ce poste, pour aider la saisie de l'affectation.</summary>
    public ObservableCollection<string> EpnConnus { get; } = [];

    [ObservableProperty] private LigneRevueAcces? _compteChoisi;
    [ObservableProperty] private string _nouvelIdentifiant = "";
    [ObservableProperty] private string _nouveauNom = "";
    [ObservableProperty] private Profil _nouveauProfil = Profil.ChargeEtude;
    [ObservableProperty] private LigneRevueAcces? _nouveauChef;
    [ObservableProperty] private string _nouveauMotDePasse = "";
    [ObservableProperty] private string _codeEpn = "";
    [ObservableProperty] private LigneRevueAcces? _chefDuCompte;
    [ObservableProperty] private string? _information;

    partial void OnCompteChoisiChanged(LigneRevueAcces? value)
        => ChefDuCompte = value?.ChefEquipe is string c ? Chefs.FirstOrDefault(x => x.Identifiant == c) : null;

    private void Charger(int? choisir)
    {
        using var db = _fabrique.Ouvrir();
        var lignes = new ServiceComptes(db).RevueDesAcces();
        Comptes.Clear();
        foreach (var l in lignes) Comptes.Add(l);
        Chefs.Clear();
        foreach (var l in lignes.Where(l => l.Profil == Profil.ChefEquipe && l.Actif)) Chefs.Add(l);
        EpnConnus.Clear();
        foreach (var c in db.Epns.AsNoTracking().Select(e => e.Code).Distinct().OrderBy(c => c).ToList()) EpnConnus.Add(c);
        CompteChoisi = choisir is int id ? Comptes.FirstOrDefault(c => c.Id == id) : null;
    }

    private int Choisi() => CompteChoisi?.Id ?? throw new ErreurMetier("Choisissez d'abord un compte.");

    private void Agir(Action<ServiceComptes, int> action, Func<string, string> message)
    {
        Information = null;
        var id = Choisi();
        var identifiant = CompteChoisi!.Identifiant;
        using (var db = _fabrique.Ouvrir()) action(new ServiceComptes(db), id);
        Charger(id);
        Information = message(identifiant);
    }

    [RelayCommand]
    private void Creer() => Executer(() =>
    {
        Information = null;
        if (string.IsNullOrWhiteSpace(NouvelIdentifiant) || string.IsNullOrWhiteSpace(NouveauNom))
            throw new ErreurMetier("L'identifiant et le nom sont obligatoires.");
        int id;
        using (var db = _fabrique.Ouvrir())
            id = new ServiceComptes(db).Creer(NouvelIdentifiant, NouveauNom.Trim(), NouveauProfil, NouveauMotDePasse,
                NouveauProfil == Profil.ChargeEtude ? NouveauChef?.Id : null).Id;
        Charger(id);
        Information = $"Compte {CompteChoisi?.Identifiant} créé.";
        NouvelIdentifiant = NouveauNom = NouveauMotDePasse = "";
    });

    [RelayCommand]
    private void Affecter() => Executer(() =>
    {
        var code = CodeEpn.Trim().ToUpperInvariant();
        if (code.Length == 0) throw new ErreurMetier("Indiquez le code de l'EPN.");
        Agir((s, id) => s.Affecter(id, code), u => $"EPN {code} affecté à {u}.");
    });

    [RelayCommand]
    private void Desaffecter() => Executer(() =>
    {
        var code = CodeEpn.Trim().ToUpperInvariant();
        Agir((s, id) => s.Desaffecter(id, code), u => $"EPN {code} retiré à {u}.");
    });

    [RelayCommand]
    private void Rattacher() => Executer(() =>
        Agir((s, id) => s.RattacherAChef(id, ChefDuCompte?.Id),
            u => ChefDuCompte is { } c ? $"{u} rattaché(e) à l'équipe de {c.Identifiant}." : $"{u} n'est plus rattaché(e) à un chef d'équipe."));

    [RelayCommand]
    private void Desactiver() => Executer(() =>
    {
        if (CompteChoisi is null) throw new ErreurMetier("Choisissez d'abord un compte.");
        if (!Dialogues.Confirmer($"Désactiver le compte {CompteChoisi.Identifiant} ? Il ne pourra plus se connecter (le compte n'est jamais supprimé).")) return;
        Agir((s, id) => s.Desactiver(id), u => $"Compte {u} désactivé.");
    });

    [RelayCommand]
    private void Reactiver() => Executer(() => Agir((s, id) => s.Reactiver(id), u => $"Compte {u} réactivé."));

    [RelayCommand]
    private void ReinitialiserMotDePasse() => Executer(() =>
    {
        if (CompteChoisi is null) throw new ErreurMetier("Choisissez d'abord un compte.");
        var mdp = Dialogues.Demander($"Nouveau mot de passe pour {CompteChoisi.Identifiant} (8 caractères au moins) :");
        if (mdp is null) return;
        Agir((s, id) => s.ChangerMotDePasse(id, mdp), u => $"Mot de passe de {u} réinitialisé.");
    });

    [RelayCommand]
    private void Retour() => _retour();
}
