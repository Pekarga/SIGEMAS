namespace Sigemas.Noyau;

/// <summary>Population de personnel d'un compte budgétaire.</summary>
public enum Population { Permanent, Contractuel }

/// <summary>Catégorie de fonctionnaire.</summary>
public enum Categorie { A, B, C, D, Autre }

/// <summary>Identifiant d'un compte : un même code peut exister pour les deux populations.</summary>
public readonly record struct CleCompte(string Code, Population Population)
{
    public static CleCompte Permanent(string code) => new(code, Population.Permanent);
    public override string ToString() => $"{Code} ({Population})";
}

/// <summary>Ligne de la nomenclature budgétaire.</summary>
public sealed record CompteBudgetaire(CleCompte Cle, string Libelle, string Rubrique, int Ordre);

/// <summary>Codes des comptes utilisés par les règles de calcul.</summary>
public static class ComptesReference
{
    public const string ImpotPatronal = "629131";
    public const string TaxeApprentissage = "629132";
    public const string Tfpc = "629133";
    public const string ImpotSalarie = "629134";
    public const string CgraeSalarie = "648110";
    public const string CgraePatronal = "648120";
    public const string IndemniteResidence = "663300";
    public const string CnpsSalarie = "664310";
    public const string CnpsEmployeur = "664320";
    public const string RemunerationContractuel = "662110";

    /// <summary>Compte de traitement de la catégorie (661100 à 661400, 661900 pour les autres).</summary>
    public static string Traitement(Categorie categorie) => categorie switch
    {
        Categorie.A => "661100",
        Categorie.B => "661200",
        Categorie.C => "661300",
        Categorie.D => "661400",
        Categorie.Autre => "661900",
        _ => throw new ArgumentOutOfRangeException(nameof(categorie)),
    };
}
