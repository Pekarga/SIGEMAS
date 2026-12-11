using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;
using Sigemas.Noyau.Calcul;

namespace Sigemas.Presentation.ViewModels;

/// <summary>M4/M5 : liste des mouvements de l'EPN, saisie avec aperçu du coût, pièce, validation et annulation.</summary>
public sealed partial class MouvementsViewModel : ViewModelBase
{
    public const long TailleMaxPiece = 20L * 1024 * 1024;

    private readonly FabriqueContexte _fabrique;
    private readonly IDialogues _dialogues;
    private readonly int _campagneId;
    private readonly int _epnId;
    private ParametresCampagne? _parametres;

    public MouvementsViewModel(FabriqueContexte fabrique, IDialogues dialogues, int campagneId, int epnId)
    {
        (_fabrique, _dialogues, _campagneId, _epnId) = (fabrique, dialogues, campagneId, epnId);
        Formulaire.PropertyChanged += (_, _) => CalculerApercu();
        // Chargement sous Executer : une erreur s'affiche dans l'écran au lieu de laisser un onglet vide.
        Executer(() =>
        {
            using (var db = fabrique.Ouvrir())
            {
                _parametres = db.Campagnes.AsNoTracking().Single(c => c.Id == campagneId).Parametres;
                foreach (var a in new ServiceAgents(db).Lister(epnId)) Formulaire.Agents.Add(a);
            }
            Charger(null);
        });
    }

    public FormulaireMouvement Formulaire { get; } = new();
    public ObservableCollection<DetailMouvement> Mouvements { get; } = [];

    [ObservableProperty] private DetailMouvement? _mouvementChoisi;
    [ObservableProperty] private string? _apercu;

    /// <summary>Recharge la liste des agents (après une modification dans l'onglet Agents).</summary>
    public void RafraichirAgents() => Executer(() =>
    {
        using var db = _fabrique.Ouvrir();
        var choisi = Formulaire.Agent?.Id;
        Formulaire.Agents.Clear();
        foreach (var a in new ServiceAgents(db).Lister(_epnId)) Formulaire.Agents.Add(a);
        Formulaire.Agent = Formulaire.Agents.FirstOrDefault(a => a.Id == choisi);
        Charger(MouvementChoisi?.MouvementId);
    });

    private void Charger(int? choisir)
    {
        using var db = _fabrique.Ouvrir();
        Mouvements.Clear();
        foreach (var m in new ServiceFiche(db).Calculer(_campagneId, _epnId).Mouvements) Mouvements.Add(m);
        MouvementChoisi = Mouvements.FirstOrDefault(m => m.MouvementId == choisir);
    }

    private void CalculerApercu()
    {
        if (_parametres is null) return;
        try
        {
            var r = MoteurCalcul.Calculer(Formulaire.Construire(), _parametres);
            Apercu = $"Rappel N : {Format.Montant(r.Rappel.Total)} · Encours N+1 : {Format.Montant(r.Encours.Total)} · Total : {Format.Montant(r.Total.Total)}";
        }
        catch (Exception e) when (e is ErreurMetier or OverflowException)
        {
            Apercu = null;
        }
    }

    [RelayCommand]
    private void Enregistrer() => Executer(() =>
    {
        var m = Formulaire.Construire();
        int id;
        using (var db = _fabrique.Ouvrir()) id = new ServiceMouvements(db).Ajouter(_campagneId, _epnId, Formulaire.Agent?.Id, m).Id;
        Charger(id);
    });

    [RelayCommand]
    private void JoindrePiece() => SurChoisi(id =>
    {
        var chemin = _dialogues.ChoisirFichier("Pièces (*.pdf;*.jpg;*.png)|*.pdf;*.jpg;*.jpeg;*.png|Tous les fichiers|*.*");
        if (chemin is null) return;
        byte[] contenu;
        try
        {
            var taille = new FileInfo(chemin).Length;
            if (taille > TailleMaxPiece) throw new ErreurMetier("La pièce dépasse 20 Mo.");
            if (taille == 0) throw new ErreurMetier("La pièce justificative est vide.");
            contenu = File.ReadAllBytes(chemin);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ErreurMetier($"Impossible de lire la pièce : {e.Message}");
        }
        using var db = _fabrique.Ouvrir();
        new ServiceMouvements(db).JoindrePiece(id, Path.GetFileName(chemin), contenu);
    });

    [RelayCommand]
    private void ValiderMouvement() => SurChoisi(id =>
    {
        using var db = _fabrique.Ouvrir();
        new ServiceMouvements(db).Valider(id);
    });

    [RelayCommand]
    private void Annuler() => SurChoisi(id =>
    {
        var motif = _dialogues.Demander("Motif de l'annulation (obligatoire) :");
        if (motif is null) return;
        using var db = _fabrique.Ouvrir();
        new ServiceMouvements(db).Annuler(id, motif);
    });

    private void SurChoisi(Action<int> action) => Executer(() =>
    {
        var id = MouvementChoisi?.MouvementId ?? throw new ErreurMetier("Choisissez d'abord un mouvement dans la liste.");
        action(id);
        Charger(id);
    });
}
