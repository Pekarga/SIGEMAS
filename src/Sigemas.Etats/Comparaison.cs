using System.Globalization;
using Sigemas.Donnees.Services;

namespace Sigemas.Etats;

/// <summary>Textes communs aux exports de la comparaison pluriannuelle (M11).</summary>
public static class TextesComparaison
{
    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

    public static string Axe(AxeComparaison axe) => axe switch
    {
        AxeComparaison.Epn => "PAR EPN",
        AxeComparaison.Section => "PAR MINISTÈRE",
        _ => "PAR COMPTE",
    };

    public static string Titre(ResultatComparaison r) => $"COMPARAISON DES EXERCICES {r.ExerciceA} ET {r.ExerciceB} {Axe(r.Axe)}";

    public static string Perimetre(ResultatComparaison r) =>
        (r.Filtre is null ? "Tous les EPN de votre périmètre" : $"Limité à {r.Filtre}")
        + string.Create(Fr, $" · seuil d'alerte CI-12 : {r.Seuil * 100:0.#} %");

    public static string[] Colonnes(ResultatComparaison r) =>
    [
        r.Axe switch { AxeComparaison.Epn => "EPN", AxeComparaison.Section => "Section", _ => "Compte" }, "Libellé",
        $"Projet {r.ExerciceA}", $"Projet {r.ExerciceB}", "Écart", "Écart %",
        "Δ budget actuel", "Δ sorties", "Δ entrées", "Δ ajustements", "Au-delà du seuil",
    ];

    public static string Pourcentage(decimal? p) => p is decimal x ? string.Create(Fr, $"{x * 100:+0.0;-0.0;0.0} %") : "nouveau";
}
