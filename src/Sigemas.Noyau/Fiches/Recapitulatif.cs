using Sigemas.Noyau.Controles;

namespace Sigemas.Noyau.Fiches;

/// <summary>Totaux d'une fiche EPN repris dans le récapitulatif (M10).</summary>
public sealed record TotauxEpn(decimal Vote, decimal Actuel, decimal Execution, decimal Demande, decimal Projet, decimal RessourcesPropres)
{
    public static TotauxEpn Zero { get; } = new(0m, 0m, 0m, 0m, 0m, 0m);

    /// <summary>Estimation au 31/12 (guide DCB) : exécution au mois de référence ÷ nombre de mois écoulés × 12.</summary>
    public decimal Estimer(int moisReference) => Execution * 12m / moisReference;

    /// <summary>Subvention de personnel : projet N+1 moins ressources propres.</summary>
    public decimal Subvention => Projet - RessourcesPropres;

    /// <summary>Variation : projet N+1 moins budget actuel N.</summary>
    public decimal Variation => Projet - Actuel;

    public static TotauxEpn operator +(TotauxEpn a, TotauxEpn b) => new(
        a.Vote + b.Vote, a.Actuel + b.Actuel, a.Execution + b.Execution, a.Demande + b.Demande, a.Projet + b.Projet,
        a.RessourcesPropres + b.RessourcesPropres);
}

/// <param name="ProjetFige">Projet N+1 de la dernière version validée de la fiche, sinon null.</param>
public sealed record LigneRecap(
    int Numero, string CodeEpn, string Sigle, string Statut, TotauxEpn Totaux, string? Commentaire, string? PriseEnCompte, decimal? ProjetFige);

public sealed record SectionRecap(string Code, string Libelle, IReadOnlyList<LigneRecap> Lignes, TotauxEpn SousTotal);

public sealed record Recap(IReadOnlyList<SectionRecap> Sections, TotauxEpn Total);

/// <summary>M10 : synthèse par section et récapitulatif, avec le contrôle de consolidation CI-10. Pur.</summary>
public static class ConstructeurRecap
{
    private static readonly System.Globalization.CultureInfo Fr = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");

    public static Recap Construire(IEnumerable<(string CodeSection, string LibelleSection, LigneRecap Ligne)> lignes)
    {
        var numero = 0;
        var sections = lignes
            .GroupBy(l => l.CodeSection)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g =>
            {
                var membres = g.Select(x => x.Ligne).OrderBy(l => l.Sigle, StringComparer.CurrentCultureIgnoreCase)
                    .Select(l => l with { Numero = ++numero }).ToList();
                return new SectionRecap(g.Key, g.First().LibelleSection, membres, Somme(membres.Select(m => m.Totaux)));
            })
            .ToList();
        return new Recap(sections, Somme(sections.Select(s => s.SousTotal)));
    }

    /// <summary>CI-10 : sous-totaux et total égaux aux sommes ; projet figé d'une fiche validée égal au projet recalculé.</summary>
    public static IReadOnlyList<Anomalie> Controler(Recap recap)
    {
        var anomalies = new List<Anomalie>();
        foreach (var s in recap.Sections)
        {
            if (Somme(s.Lignes.Select(l => l.Totaux)) != s.SousTotal)
                anomalies.Add(new Anomalie("CI-10", NiveauControle.Bloquant,
                    $"Section {s.Code} : le sous-total ne correspond pas à la somme de ses fiches EPN.", "S:" + s.Code));
            foreach (var l in s.Lignes.Where(l => l.ProjetFige is decimal f && f != l.Totaux.Projet))
                anomalies.Add(new Anomalie("CI-10", NiveauControle.Bloquant,
                    string.Create(Fr, $"{l.Sigle} : la fiche validée porte un projet de {l.ProjetFige:N0} mais le recalcul donne {l.Totaux.Projet:N0} (paramètres modifiés depuis la validation ?)."),
                    "EPN:" + l.CodeEpn));
        }
        if (Somme(recap.Sections.Select(s => s.SousTotal)) != recap.Total)
            anomalies.Add(new Anomalie("CI-10", NiveauControle.Bloquant,
                "Le total du récapitulatif ne correspond pas à la somme des sections.", "TOTAL"));
        return anomalies;
    }

    private static TotauxEpn Somme(IEnumerable<TotauxEpn> totaux) => totaux.Aggregate(TotauxEpn.Zero, (a, b) => a + b);
}
