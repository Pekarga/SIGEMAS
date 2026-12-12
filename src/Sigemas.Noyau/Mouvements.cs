namespace Sigemas.Noyau;

/// <summary>Sens d'un mouvement sur la masse salariale.</summary>
public enum Sens { Entree, Sortie }

/// <summary>Nature du mouvement (libellé des états) ; le calcul dépend du record, pas de ce type.</summary>
public enum TypeMouvement
{
    GlissementCategoriel, Avancement, TransfertSolde, SpecialiteMedicale, PrimeExceptionnelle, Recrutement,
    PrimeIndemnite, CapitalDeces, FraisObseques, Arrieres, Regularisation,
    Retraite, Deces, MiseADisposition, AvantageHorsBulletin, MesurePonctuelleN,
    RecrutementContractuel, DepartContractuel,
}

/// <summary>Données du bulletin de paie de l'agent.</summary>
public sealed record Bulletin(decimal SoldeBase, decimal Its, decimal BrutImposable)
{
    /// <summary>RG-02 : ITS ÷ brut imposable ; 0 si le brut imposable est nul.</summary>
    public decimal Ratio => BrutImposable > 0m ? Its / BrutImposable : 0m;
}

/// <summary>Mouvement saisi pour un EPN.</summary>
public abstract record Mouvement(TypeMouvement Type, Sens Sens, DateOnly DateEffet);

/// <summary>Glissement catégoriel ou avancement : changement d'indice d'un agent.</summary>
public sealed record ChangementIndice(
    TypeMouvement Type, Sens Sens, DateOnly DateEffet,
    Categorie Categorie, int AncienIndice, int NouvelIndice, Bulletin Bulletin)
    : Mouvement(Type, Sens, DateEffet);

/// <summary>Coût d'un mouvement, scindé en rappel N et encours N+1.</summary>
public sealed record ResultatMouvement(Mouvement Mouvement, Ventilation Rappel, Ventilation Encours)
{
    public Ventilation Total => Rappel + Encours;
}

/// <summary>Indemnité mensuelle figurant sur le bulletin (compte du personnel permanent).</summary>
public sealed record IndemniteMensuelle(string CodeCompte, decimal Montant);

/// <summary>
/// Arrivée ou départ d'un agent avec toute sa rémunération : recrutement de fonctionnaire, transfert de solde,
/// retraite, décès, mise à disposition.
/// </summary>
public sealed record SituationAgent(
    TypeMouvement Type, Sens Sens, DateOnly DateEffet,
    Categorie Categorie, Bulletin Bulletin, IReadOnlyList<IndemniteMensuelle> Indemnites)
    : Mouvement(Type, Sens, DateEffet);

/// <summary>Périodicité de versement d'une prime ou indemnité.</summary>
public enum Periodicite { Mensuelle, Trimestrielle }

/// <summary>Changement du montant d'une prime ou indemnité (primes par thème, spécialité médicale).</summary>
public sealed record VariationIndemnite(
    TypeMouvement Type, Sens Sens, DateOnly DateEffet,
    CleCompte Compte, decimal AncienMontant, decimal NouveauMontant, Periodicite Periodicite)
    : Mouvement(Type, Sens, DateEffet);

/// <summary>Période budgétaire d'un montant forfaitaire.</summary>
public enum Periode { Rappel, Encours }

/// <summary>
/// Montant saisi tel quel : capital décès, frais d'obsèques, arriérés, régularisations, prime exceptionnelle,
/// avantages hors bulletin, mesures ponctuelles de N.
/// </summary>
public sealed record MontantForfaitaire(
    TypeMouvement Type, Sens Sens, DateOnly DateEffet,
    CleCompte Compte, decimal Montant, Periode Periode)
    : Mouvement(Type, Sens, DateEffet);

/// <summary>
/// Guide DCB : recrutement (ou départ) d'un agent contractuel. Le chapitre 662 reçoit le brut imposable moins les
/// retenues salariales (CNPS 6,3 % et impôt du livre de paie) ; les charges CNPS et fiscales vont sur leurs comptes.
/// </summary>
/// <param name="BrutImposable">Salaire brut imposable (SBI) mensuel du contrat.</param>
/// <param name="ImpotSalarie">Impôt salarié mensuel (IS + CN + IGR) repris du livre de paie.</param>
/// <param name="TauxAccidentTravail">Taux accident du travail de l'EPN (2 % à 5 % selon l'activité).</param>
public sealed record RecrutementContractuel(
    TypeMouvement Type, Sens Sens, DateOnly DateEffet,
    decimal BrutImposable, decimal ImpotSalarie, decimal TauxAccidentTravail)
    : Mouvement(Type, Sens, DateEffet);
