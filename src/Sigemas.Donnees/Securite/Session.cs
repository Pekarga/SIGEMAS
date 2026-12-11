using Sigemas.Donnees.Entites;

namespace Sigemas.Donnees.Securite;

/// <summary>Utilisateur connecté sur un poste, avec les EPN qu'il peut traiter.</summary>
public sealed record Session(
    int UtilisateurId, string Identifiant, Profil Profil, string Poste,
    IReadOnlySet<string> Epn, IReadOnlySet<int> MembresEquipe);
