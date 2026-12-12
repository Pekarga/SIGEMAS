using Sigemas.Noyau;

namespace Sigemas.Donnees.Entites;

/// <summary>Entité rattachée à un exercice : figée quand l'exercice est clôturée (RG-11).</summary>
public interface IAppartientAExercice
{
    int ExerciceId { get; }
}

/// <summary>Section ministérielle (ex. 333).</summary>
public class Section
{
    public int Id { get; set; }
    public required string Code { get; set; }
    public required string Libelle { get; set; }
}

public class Programme
{
    public int Id { get; set; }
    public int SectionId { get; set; }
    public required string Code { get; set; }
    public required string Libelle { get; set; }
}

public enum TypeEpn { EPA, EPIC }

/// <summary>Établissement public national, pour un exercice donné.</summary>
public class Epn : IAppartientAExercice
{
    public int Id { get; set; }
    public int ExerciceId { get; set; }
    public required string Sigle { get; set; }
    public required string Code { get; set; }
    public required string Nom { get; set; }
    public TypeEpn Type { get; set; }
    public int SectionId { get; set; }
    public int? ProgrammeId { get; set; }
    public string? ChargeEtude { get; set; }

    /// <summary>Code de l'EPN dans SIGOBE (ex. 26041), gardé à part du code de l'EPN pour reconnaître les fichiers importés.</summary>
    public string? CodeSigobe { get; set; }

    /// <summary>Taux de la prime d'intéressement (fraction des recettes recouvrées) ; null si l'EPN n'y a pas droit. Saisi par le chargé d'étude.</summary>
    public decimal? TauxInteressement { get; set; }
}

/// <summary>Compte de la nomenclature budgétaire, identifié par (Code, Population).</summary>
public class Compte
{
    public required string Code { get; set; }
    public Population Population { get; set; }
    public required string Libelle { get; set; }
    public required string Rubrique { get; set; }
    public int Ordre { get; set; }

    public CompteBudgetaire VersNoyau() => new(new CleCompte(Code, Population), Libelle, Rubrique, Ordre);
}

public enum StatutExercice { Ouvert, Clos }

/// <summary>Exercice budgétaire d'un exercice N+1.</summary>
public class Exercice
{
    public int Id { get; set; }
    public int ExerciceN1 { get; set; }
    public StatutExercice Statut { get; set; }
    public required ParametresExercice Parametres { get; set; }
}

/// <summary>M3 : agent d'un EPN pour un exercice.</summary>
public class Agent : IAppartientAExercice
{
    public int Id { get; set; }
    public int ExerciceId { get; set; }
    public int EpnId { get; set; }
    public required string Matricule { get; set; }
    public required string Nom { get; set; }
    public string? Emploi { get; set; }
    public Categorie Categorie { get; set; }
    public int Indice { get; set; }
    public decimal SoldeBase { get; set; }
    public decimal Its { get; set; }
    public decimal BrutImposable { get; set; }
    public List<IndemniteMensuelle> Indemnites { get; set; } = [];

    public Bulletin Bulletin => new(SoldeBase, Its, BrutImposable);
}
