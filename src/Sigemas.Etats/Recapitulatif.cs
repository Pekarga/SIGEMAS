using Sigemas.Donnees.Services;

namespace Sigemas.Etats;

/// <summary>Textes communs aux exports Excel et PDF du récapitulatif (M10).</summary>
public static class TextesRecap
{
    public static string Titre(DonneesRecap d, Identification id)
    {
        var titre = d.Section is not null
            ? $"SYNTHÈSE PAR MINISTÈRE DE LA MASSE SALARIALE {d.ExerciceN1} DES EPN"
            : d.National
                ? $"RÉCAPITULATIF NATIONAL DE LA MASSE SALARIALE {d.ExerciceN1} DES EPN PAR SECTION"
                : $"RÉCAPITULATIF DE LA MASSE SALARIALE {d.ExerciceN1} DES EPN PAR SECTION";
        return titre + (id.Provisoire ? " (PROVISOIRE)" : "");
    }

    public static string Perimetre(DonneesRecap d) => d.Section
        ?? (d.National ? "Tous les EPN de l'exercice" : "EPN de votre périmètre (récapitulatif partiel)");

    public static string LibelleExecution(int n1, int moisReference) =>
        $"Exécution au {DateTime.DaysInMonth(n1 - 1, moisReference):00}/{moisReference:00}/{n1 - 1}";

    public static string[] Colonnes(int n1, int moisReference = 6) =>
    [
        "N°", "Sigle", $"Budget voté {n1 - 1}", $"Budget actuel {n1 - 1}", LibelleExecution(n1, moisReference), $"Estimation au 31/12/{n1 - 1}",
        $"Demande {n1} de l'EPN", $"Projet de budget {n1}", $"Ressources propres {n1}", $"Subvention personnel {n1}",
        $"Variation ({n1}-{n1 - 1})", "Statut de la fiche", "Commentaires", "Prise en compte des observations DCB",
    ];

    public static IReadOnlyList<(string Libelle, decimal Montant)> LignesCadrage(Donnees.Entites.Cadrage k) =>
    [
        ("Cadrage transmis", k.CadrageTransmis),
        ("Mesures nouvelles", k.MesuresNouvelles),
        ("Transferts de solde", k.TransfertsSolde),
        ("Mesures additionnelles", k.MesuresAdditionnelles),
        ("Sorties de carrière", k.SortiesCarriere),
    ];
}
