using CommunityToolkit.Mvvm.ComponentModel;

namespace Sigemas.Presentation.ViewModels;

/// <summary>Une année de l'historique d'exécution, saisie dans l'onglet Fiche (champ vide = année non renseignée).</summary>
public sealed partial class LigneHistorique(int annee) : ObservableObject
{
    public int Annee { get; } = annee;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(Disponible))] private string _budgetFinal = "";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Disponible))] private string _execution = "";

    public string Disponible => Format.LireMontant(BudgetFinal, out var b) && Format.LireMontant(Execution, out var e) ? Format.Montant(b - e) : "";
}
