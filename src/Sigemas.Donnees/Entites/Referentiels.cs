using Sigemas.Noyau;

namespace Sigemas.Donnees.Entites;

/// <summary>Entité rattachée à une campagne : figée quand la campagne est clôturée (RG-11).</summary>
public interface IAppartientACampagne
{
    int CampagneId { get; }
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

/// <summary>Établissement public national, pour une campagne donnée.</summary>
public class Epn : IAppartientACampagne
{
    public int Id { get; set; }
    public int CampagneId { get; set; }
    public required string Sigle { get; set; }
    public required string Code { get; set; }
    public required string Nom { get; set; }
    public TypeEpn Type { get; set; }
    public int SectionId { get; set; }
    public int? ProgrammeId { get; set; }
    public string? ChargeEtude { get; set; }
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

public enum StatutCampagne { Ouverte, Cloturee }

/// <summary>Campagne budgétaire d'un exercice N+1.</summary>
public class Campagne
{
    public int Id { get; set; }
    public int ExerciceN1 { get; set; }
    public StatutCampagne Statut { get; set; }
    public required ParametresCampagne Parametres { get; set; }
}

/// <summary>M3 : agent d'un EPN pour une campagne.</summary>
public class Agent : IAppartientACampagne
{
    public int Id { get; set; }
    public int CampagneId { get; set; }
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
