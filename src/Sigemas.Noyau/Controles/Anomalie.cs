namespace Sigemas.Noyau.Controles;

/// <summary>Bloquant : la saisie est refusée. Alerte : à commenter avant validation de la fiche.</summary>
public enum NiveauControle { Bloquant, Alerte }

/// <summary>
/// Résultat d'un contrôle interne (section 7). <see cref="Cle"/> identifie l'occurrence pour son commentaire :
/// <c>M:&lt;mouvementId&gt;</c>, <c>C:&lt;code&gt;:&lt;population&gt;</c> ou <c>EPN</c>.
/// </summary>
public sealed record Anomalie(string Code, NiveauControle Niveau, string Message, string Cle);
