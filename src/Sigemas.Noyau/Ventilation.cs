using System.Collections.Immutable;

namespace Sigemas.Noyau;

/// <summary>Montants répartis par compte budgétaire. Immuable.</summary>
public sealed class Ventilation
{
    private readonly ImmutableDictionary<CleCompte, decimal> _lignes;

    private Ventilation(ImmutableDictionary<CleCompte, decimal> lignes) => _lignes = lignes;

    public static Ventilation Vide { get; } = new(ImmutableDictionary<CleCompte, decimal>.Empty);

    public IReadOnlyDictionary<CleCompte, decimal> Lignes => _lignes;

    public decimal Total => _lignes.Values.Sum();

    public decimal Montant(CleCompte compte) => _lignes.TryGetValue(compte, out var m) ? m : 0m;

    /// <summary>Ajoute un montant sur un compte (cumulé si le compte est déjà présent).</summary>
    public Ventilation Avec(CleCompte compte, decimal montant)
        => new(_lignes.SetItem(compte, Montant(compte) + montant));

    public static Ventilation operator +(Ventilation a, Ventilation b)
        => b._lignes.Aggregate(a, (acc, l) => acc.Avec(l.Key, l.Value));
}
