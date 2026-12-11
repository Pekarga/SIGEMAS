using System.Text.Json;
using Sigemas.Noyau;
using Sigemas.Noyau.Fiches;

namespace Sigemas.Donnees.Entites;

public enum StatutMouvement { Brouillon, Valide, Annule }

/// <summary>Mouvement saisi pour un EPN ; le détail est le record du noyau sérialisé en JSON.</summary>
public class MouvementSaisi : IAppartientAExercice
{
    public int Id { get; set; }
    public int ExerciceId { get; set; }
    public int EpnId { get; set; }
    public int? AgentId { get; set; }
    public TypeMouvement Type { get; set; }
    public Sens Sens { get; set; }
    public StatutMouvement Statut { get; set; }
    public PieceJustificative? Piece { get; set; }
    public required string DonneesJson { get; set; }
    public DateTime CreeLe { get; set; }

    /// <summary>Utilisateur qui a saisi le mouvement (séparation saisie / validation, CI-14).</summary>
    public int CreePar { get; set; }

    /// <summary>Raison de l'annulation : un mouvement n'est jamais supprimé, il est annulé (section 7).</summary>
    public string? MotifAnnulation { get; set; }

    /// <summary>Fichier importé dont provient le mouvement (données de la Solde), sinon null.</summary>
    public int? FichierImporteId { get; set; }

    public Mouvement VersNoyau() => VersNoyauDepuis(DonneesJson)!;

    public static Mouvement? VersNoyauDepuis(string json) => JsonSerializer.Deserialize<Mouvement>(json, JsonMouvements.Options);

    public static string EnJson(Mouvement m) => JsonSerializer.Serialize(m, JsonMouvements.Options);
}

/// <summary>M12 : pièce justificative stockée dans la base avec son mouvement (ADR-002).</summary>
public class PieceJustificative : IAppartientAExercice
{
    public int Id { get; set; }
    public int ExerciceId { get; set; }
    public int MouvementId { get; set; }
    public required string NomFichier { get; set; }
    public required byte[] Contenu { get; set; }
}

/// <summary>Budget voté, actuel, exécution, demande et ajustement d'un compte pour un EPN.</summary>
public class LigneBudgetSaisie : IAppartientAExercice
{
    public int Id { get; set; }
    public int ExerciceId { get; set; }
    public int EpnId { get; set; }
    public required string Code { get; set; }
    public Population Population { get; set; }
    public decimal Vote { get; set; }
    public decimal Actuel { get; set; }
    public decimal Execution { get; set; }
    public decimal Demande { get; set; }
    public decimal Ajustement { get; set; }
    public string? Observation { get; set; }

    public CleCompte Cle => new(Code, Population);

    public LigneBudget VersNoyau() => new(Vote, Actuel, Execution, Demande, Ajustement, Observation);
}
