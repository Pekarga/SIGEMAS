namespace Sigemas.Noyau;

/// <summary>Libellés des natures de mouvement dans les écrans et les états.</summary>
public static class LibellesMouvement
{
    public static string De(TypeMouvement type) => type switch
    {
        TypeMouvement.GlissementCategoriel => "Glissements catégoriels",
        TypeMouvement.Avancement => "Avancements indiciaires",
        TypeMouvement.TransfertSolde => "Transferts de solde",
        TypeMouvement.SpecialiteMedicale => "Spécialités médicales",
        TypeMouvement.PrimeExceptionnelle => "Primes exceptionnelles",
        TypeMouvement.Recrutement => "Recrutements",
        TypeMouvement.PrimeIndemnite => "Primes et indemnités",
        TypeMouvement.CapitalDeces => "Capital décès",
        TypeMouvement.FraisObseques => "Frais d'obsèques",
        TypeMouvement.Arrieres => "Arriérés",
        TypeMouvement.Regularisation => "Régularisations",
        TypeMouvement.Retraite => "Retraites",
        TypeMouvement.Deces => "Décès",
        TypeMouvement.MiseADisposition => "Mises à disposition",
        TypeMouvement.AvantageHorsBulletin => "Avantages hors bulletin",
        TypeMouvement.MesurePonctuelleN => "Mesures ponctuelles de l'exercice en cours",
        TypeMouvement.RecrutementContractuel => "Recrutements de contractuels",
        TypeMouvement.DepartContractuel => "Départs de contractuels",
        _ => type.ToString(),
    };
}
