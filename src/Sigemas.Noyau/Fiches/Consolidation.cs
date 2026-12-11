namespace Sigemas.Noyau.Fiches;

/// <summary>M7 : consolide budgets et mouvements calculés en fiche budgétaire.</summary>
public static class Consolidation
{
    public static FicheBudgetaire Construire(
        IReadOnlyList<CompteBudgetaire> nomenclature,
        IReadOnlyDictionary<CleCompte, LigneBudget> budgets,
        IEnumerable<ResultatMouvement> resultats)
    {
        var connus = nomenclature.Select(c => c.Cle).ToHashSet();
        var entrees = new Dictionary<CleCompte, decimal>();
        var sorties = new Dictionary<CleCompte, decimal>();

        foreach (var cle in budgets.Keys)
            if (!connus.Contains(cle)) throw new CompteInconnu(cle);

        foreach (var r in resultats)
        {
            var cible = r.Mouvement.Sens == Sens.Entree ? entrees : sorties;
            foreach (var (cle, montant) in r.Total.Lignes)
            {
                if (!connus.Contains(cle)) throw new CompteInconnu(cle);
                cible[cle] = cible.GetValueOrDefault(cle) + montant;
            }
        }

        var lignes = nomenclature.OrderBy(c => c.Ordre).Select(c =>
        {
            var b = budgets.GetValueOrDefault(c.Cle) ?? LigneBudget.Vide;
            return new LigneFiche(c, b.Vote, b.Actuel, b.Execution,
                sorties.GetValueOrDefault(c.Cle), entrees.GetValueOrDefault(c.Cle), b.Ajustement, b.Demande, b.Observation);
        }).ToList();

        var sousTotaux = lignes
            .GroupBy(l => (l.Compte.Cle.Population, l.Compte.Rubrique))
            .Select(g => TotalFiche.Sommer("Sous-total " + g.Key.Rubrique, g))
            .ToList();

        var totauxPopulation = lignes
            .GroupBy(l => l.Compte.Cle.Population)
            .Select(g => TotalFiche.Sommer(g.Key == Population.Permanent ? "Total permanents" : "Total contractuels", g))
            .ToList();

        return new FicheBudgetaire(lignes, sousTotaux, totauxPopulation,
            TotalFiche.Sommer("Total général charges de personnel", lignes));
    }
}
