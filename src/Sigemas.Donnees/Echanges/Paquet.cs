using Sigemas.Donnees.Entites;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Echanges;

/// <summary>En-tête d'un paquet d'échange : ce qu'il contient, qui l'a émis, et l'empreinte SHA-256 de son contenu.</summary>
public sealed record Manifeste(int Format, int ExerciceN1, string CodeEpn, string Sigle, string Emetteur, string Poste, DateTime LeUtc,
    string Empreinte, int Agents, int Mouvements);

/// <summary>Résumé montré avant l'import, et rendu après.</summary>
/// <param name="DerniereModificationLocale">Dernière écriture du journal de ce poste pour l'EPN, pour avertir si elle est postérieure au paquet.</param>
public sealed record ResumePaquet(string CodeEpn, string Sigle, int ExerciceN1, string Emetteur, string Poste, DateTime LeUtc, string Empreinte,
    int Agents, int Mouvements, DateTime? DerniereModificationLocale = null);

/// <summary>Contenu d'un paquet d'échange EPN (ADR-002) : toutes les données d'un EPN pour un exercice, avec leurs pièces.</summary>
internal sealed record ContenuPaquet(
    EpnPaquet Epn,
    List<AgentPaquet> Agents,
    List<FichierPaquet> Fichiers,
    List<MouvementPaquet> Mouvements,
    List<LigneBudgetPaquet> Budget,
    List<HistoriquePaquet> Historique,
    ComplementPaquet? Complement,
    List<CommentairePaquet> Commentaires,
    List<VersionPaquet> Versions,
    List<JournalPaquet> Journal);

internal sealed record EpnPaquet(string Code, string Sigle, string Nom, TypeEpn Type, string CodeSection, string LibelleSection,
    string? CodeProgramme, string? LibelleProgramme, string? ChargeEtude, decimal? TauxInteressement = null, string? CodeSigobe = null);

internal sealed record AgentPaquet(int Id, string Matricule, string Nom, string? Emploi, Categorie Categorie, int Indice,
    decimal SoldeBase, decimal Its, decimal BrutImposable, List<IndemniteMensuelle> Indemnites);

internal sealed record FichierPaquet(int Id, TypeImport Type, string NomFichier, string Empreinte, byte[] Contenu, DateTime Le, string Utilisateur, int Lignes,
    int? Annee = null, DateOnly? DateComptable = null, decimal? Montant = null);

internal sealed record MouvementPaquet(int? AgentId, TypeMouvement Type, Sens Sens, StatutMouvement Statut, string DonneesJson, DateTime CreeLe,
    string CreePar, string? MotifAnnulation, int? FichierImporteId, string? NomPiece, byte[]? ContenuPiece);

internal sealed record LigneBudgetPaquet(string Code, Population Population, decimal Vote, decimal Actuel, decimal Execution, decimal Demande,
    decimal Ajustement, string? Observation);

internal sealed record HistoriquePaquet(int Annee, decimal BudgetFinal, decimal Execution);

internal sealed record ComplementPaquet(string? Evenements, string? Commentaire, string? PriseEnCompte);

internal sealed record CommentairePaquet(string Code, string Cle, string Texte, string Auteur, DateTime Le);

internal sealed record VersionPaquet(int Numero, StatutFiche Statut, string ValideePar, DateTime ValideeLe, string ParametresJson, string FicheJson,
    string? MotifReouverture);

/// <summary>Extrait du journal de l'EPN sur le poste émetteur, gardé pour le contrôle (il n'est pas réinjecté dans le journal local).</summary>
internal sealed record JournalPaquet(DateTime HorodatageUtc, string Utilisateur, string Poste, ActionJournal Action, string TypeObjet, string IdObjet,
    string? AncienneValeur, string? NouvelleValeur, string Empreinte);
