namespace Sigemas.Noyau.Fiches;

/// <summary>Montants d'un EPN, d'un ministère ou d'un compte comparés d'un exercice à l'autre (RG-01 : projet = actuel − sorties + entrées + ajustements).</summary>
public sealed record MontantsCompares(decimal Actuel, decimal Sorties, decimal Entrees, decimal Ajustement)
{
    public static MontantsCompares Zero { get; } = new(0m, 0m, 0m, 0m);

    public decimal Projet => Actuel - Sorties + Entrees + Ajustement;

    public static MontantsCompares operator +(MontantsCompares a, MontantsCompares b) =>
        new(a.Actuel + b.Actuel, a.Sorties + b.Sorties, a.Entrees + b.Entrees, a.Ajustement + b.Ajustement);
}

/// <summary>Pont du projet A au projet B : écart = Δ budget actuel − Δ sorties + Δ entrées + Δ ajustements.</summary>
public sealed record Pont(decimal BudgetActuel, decimal Sorties, decimal Entrees, decimal Ajustements)
{
    public decimal Ecart => BudgetActuel - Sorties + Entrees + Ajustements;

    public static Pont Entre(MontantsCompares a, MontantsCompares b) =>
        new(b.Actuel - a.Actuel, b.Sorties - a.Sorties, b.Entrees - a.Entrees, b.Ajustement - a.Ajustement);
}

/// <param name="Pourcentage">Écart rapporté au projet A ; null si A est nul.</param>
/// <param name="Depasse">Variation strictement au-delà du seuil (CI-12), ou apparition d'un montant nouveau.</param>
public sealed record LigneComparaison(string Cle, string Libelle, MontantsCompares A, MontantsCompares B, decimal? Pourcentage, bool Depasse)
{
    public decimal Ecart => B.Projet - A.Projet;
    public bool Nouveau => A.Projet == 0m && B.Projet != 0m;
    public Pont Pont => Pont.Entre(A, B);
}

/// <summary>M11 : comparaison de deux exercices, par clé (EPN, section ou compte). Pur.</summary>
public static class ConstructeurComparaison
{
    public static IReadOnlyList<LigneComparaison> Comparer(
        IEnumerable<(string Cle, string Libelle, MontantsCompares Montants)> a,
        IEnumerable<(string Cle, string Libelle, MontantsCompares Montants)> b,
        decimal seuil)
    {
        static Dictionary<string, (string Libelle, MontantsCompares M)> Regrouper(IEnumerable<(string Cle, string Libelle, MontantsCompares Montants)> x) =>
            x.GroupBy(l => l.Cle).ToDictionary(g => g.Key, g => (g.Last().Libelle, g.Aggregate(MontantsCompares.Zero, (s, l) => s + l.Montants)));
        var da = Regrouper(a);
        var db = Regrouper(b);
        return da.Keys.Union(db.Keys).OrderBy(k => k, StringComparer.Ordinal)
            .Select(k =>
            {
                var ma = da.TryGetValue(k, out var xa) ? xa.M : MontantsCompares.Zero;
                var mb = db.TryGetValue(k, out var xb) ? xb.M : MontantsCompares.Zero;
                return Ligne(k, db.TryGetValue(k, out var lb) ? lb.Libelle : da[k].Libelle, ma, mb, seuil);
            })
            .ToList();
    }

    public static LigneComparaison Total(IReadOnlyList<LigneComparaison> lignes, decimal seuil) => Ligne("TOTAL", "Total",
        lignes.Aggregate(MontantsCompares.Zero, (s, l) => s + l.A), lignes.Aggregate(MontantsCompares.Zero, (s, l) => s + l.B), seuil);

    private static LigneComparaison Ligne(string cle, string libelle, MontantsCompares a, MontantsCompares b, decimal seuil)
    {
        decimal? pourcentage = a.Projet == 0m ? null : (b.Projet - a.Projet) / a.Projet;
        var depasse = pourcentage is decimal p ? Math.Abs(p) > seuil : b.Projet != 0m;
        return new LigneComparaison(cle, libelle, a, b, pourcentage, depasse);
    }
}
