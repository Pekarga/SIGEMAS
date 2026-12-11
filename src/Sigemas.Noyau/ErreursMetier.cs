namespace Sigemas.Noyau;

/// <summary>Erreur de règle de gestion, avec un message destiné au chargé d'étude.</summary>
public class ErreurMetier(string message) : Exception(message);

/// <summary>Un montant vise un compte absent de la nomenclature.</summary>
public sealed class CompteInconnu(CleCompte compte)
    : ErreurMetier($"Le compte {compte.Code} ({compte.Population}) n'existe pas dans la nomenclature.")
{
    public CleCompte Compte { get; } = compte;
}
