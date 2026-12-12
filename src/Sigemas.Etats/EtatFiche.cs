using System.Globalization;

namespace Sigemas.Etats;

/// <summary>En-tête de la fiche : section, EPN, programme, type et exercice N+1.</summary>
public sealed record EnTete(string Section, string CodeEpn, string SigleEpn, string NomEpn, string? Programme, string TypeEpn, int ExerciceN1,
    int MoisReference = 6)
{
    /// <summary>Année de l'exercice en cours (N), dont le budget voté et actuel figure sur la fiche.</summary>
    public int ExerciceN => ExerciceN1 - 1;

    /// <summary>« Exécution au 30/06/N » ou au dernier jour du mois de référence choisi.</summary>
    public string LibelleExecution => TextesRecap.LibelleExecution(ExerciceN1, MoisReference);
}

public enum GenreLigne { Compte, SousTotal, Groupe, TotalGeneral }

/// <summary>Ligne du tableau de la fiche, colonnes (a) à (j) du modèle.</summary>
public sealed record LigneEtat(
    GenreLigne Genre, string Code, string Libelle, decimal Vote, decimal Actuel, decimal Execution, decimal Sorties, decimal Entrees,
    decimal Projection, decimal Ajustement, decimal Projet, decimal Demande, string? Observation);

public sealed record PosteSynthese(string Libelle, decimal Montant);

public sealed record ExecutionAnneeEtat(int Annee, decimal BudgetFinal, decimal Execution)
{
    public decimal Disponible => BudgetFinal - Execution;
}

public sealed record AnomalieEtat(string Code, string Niveau, string Message, string? Justification);

/// <summary>Identification de l'état exporté (§7.2) : date, utilisateur, statut et version de la fiche.</summary>
public sealed record Identification(DateTime EditeLe, string Utilisateur, string Statut, int? Version, bool Provisoire, string Objet = "Fiche")
{
    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

    public string Texte => $"Édité le {EditeLe.ToString("dd/MM/yyyy 'à' HH:mm", Fr)} par {Utilisateur} · {Objet} {Statut.ToLower(Fr)}"
        + (Version is int v ? $", version {v}" : "");
}

/// <summary>Fiche budgétaire de l'EPN prête à être écrite en Excel ou en PDF (modèle « OIPR_BP »).</summary>
public sealed record EtatFiche(
    EnTete EnTete,
    IReadOnlyList<LigneEtat> Lignes,
    IReadOnlyList<PosteSynthese> EntreesEncours,
    IReadOnlyList<PosteSynthese> EntreesRappels,
    IReadOnlyList<PosteSynthese> SortiesPonctuelles,
    IReadOnlyList<PosteSynthese> SortiesExercice,
    decimal AjustementsEnHausse,
    decimal AjustementsEnBaisse,
    IReadOnlyList<PosteSynthese> RessourcesPropres,
    IReadOnlyList<ExecutionAnneeEtat> Historique,
    string? Evenements,
    string? Commentaire,
    IReadOnlyList<AnomalieEtat> Anomalies,
    Identification Identification)
{
    public LigneEtat TotalGeneral => Lignes[^1];
    public decimal TotalEntrees => EntreesEncours.Sum(p => p.Montant) + EntreesRappels.Sum(p => p.Montant);
    public decimal TotalSorties => SortiesPonctuelles.Sum(p => p.Montant) + SortiesExercice.Sum(p => p.Montant);
    public string Titre => $"PROJET DE BUDGET {EnTete.ExerciceN1} : DÉPENSES DE PERSONNEL" + (Identification.Provisoire ? " (PROVISOIRE)" : "");
}
