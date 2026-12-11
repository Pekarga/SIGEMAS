using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;
using Sigemas.Noyau.Controles;
using Sigemas.Noyau.Fiches;

namespace Sigemas.Presentation.ViewModels;

/// <summary>Anomalie de contrôle avec sa justification éventuelle.</summary>
public sealed record AlerteAffichee(Anomalie Anomalie, string? Commentaire);

/// <summary>Fiche budgétaire de l'EPN, alertes à justifier, validation et réouverture (CI-13 à CI-15).</summary>
public sealed partial class FicheViewModel : ViewModelBase
{
    private readonly FabriqueContexte _fabrique;
    private readonly IDialogues _dialogues;
    private readonly int _campagneId;
    private readonly int _epnId;

    public FicheViewModel(FabriqueContexte fabrique, IDialogues dialogues, int campagneId, int epnId)
    {
        (_fabrique, _dialogues, _campagneId, _epnId) = (fabrique, dialogues, campagneId, epnId);
        using (var db = fabrique.Ouvrir())
        {
            var code = db.Epns.AsNoTracking().Where(e => e.Id == epnId).Select(e => e.Code).Single();
            PeutValider = fabrique.Session?.PeutValider(code) == true;
        }
        Executer(Charger);
    }

    public bool PeutValider { get; }
    public ObservableCollection<LigneFiche> Lignes { get; } = [];
    public ObservableCollection<AlerteAffichee> Alertes { get; } = [];

    [ObservableProperty] private TotalFiche? _total;
    [ObservableProperty] private string _statutFiche = "";
    [ObservableProperty] private AlerteAffichee? _alerteChoisie;

    private void Charger()
    {
        using var db = _fabrique.Ouvrir();
        var r = new ServiceFiche(db).Calculer(_campagneId, _epnId);
        Lignes.Clear();
        foreach (var l in r.Fiche.Lignes) Lignes.Add(l);
        Total = r.Fiche.TotalGeneral;

        var commentaires = db.CommentairesAlerte.AsNoTracking()
            .Where(c => c.CampagneId == _campagneId && c.EpnId == _epnId).ToList()
            .ToDictionary(c => (c.Code, c.Cle), c => c.Texte);
        Alertes.Clear();
        foreach (var a in new ServiceControles(db).ControlerFiche(_campagneId, _epnId))
            Alertes.Add(new AlerteAffichee(a, commentaires.GetValueOrDefault((a.Code, a.Cle))));

        var v = new ServiceValidation(db).DerniereVersion(_campagneId, _epnId);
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
        using (var db = _fabrique.Ouvrir()) new ServiceValidation(db).Commenter(_campagneId, _epnId, a.Code, a.Cle, texte);
        Charger();
    });

    [RelayCommand]
    private void Valider() => Executer(() =>
    {
        using (var db = _fabrique.Ouvrir()) new ServiceValidation(db).Valider(_campagneId, _epnId);
        Charger();
    });

    [RelayCommand]
    private void Rouvrir() => Executer(() =>
    {
        var motif = _dialogues.Demander("Motif de la réouverture (obligatoire) :");
        if (motif is null) return;
        using (var db = _fabrique.Ouvrir()) new ServiceValidation(db).Rouvrir(_campagneId, _epnId, motif);
        Charger();
    });
}
