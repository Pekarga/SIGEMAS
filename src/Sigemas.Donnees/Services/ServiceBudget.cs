using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Services;

/// <summary>
/// Lot L3 : budget de l'EPN par compte (voté, actuel, exécution, demande, ajustement, observation) et compléments de la fiche.
/// Ajustements et observations sont réservés à qui peut valider la fiche (chef d'équipe).
/// </summary>
public sealed class ServiceBudget(SigemasContext db)
{
    public const string RefusAjustement = "Ajustements et observations réservés au chef d'équipe.";

    public void EnregistrerLigne(int exerciceId, int epnId, CleCompte cle, decimal vote, decimal actuel, decimal execution,
        decimal demande, decimal ajustement, string? observation)
    {
        Droits.ExigerSaisie(db, epnId);
        if (!db.Comptes.Any(c => c.Code == cle.Code && c.Population == cle.Population)) throw new ErreurMetier($"Compte {cle.Code} inconnu.");
        if (new[] { vote, actuel, execution, demande }.Any(m => m < 0))
            throw new ErreurMetier("Les montants voté, actuel, exécution et demande ne peuvent pas être négatifs.");
        observation = string.IsNullOrWhiteSpace(observation) ? null : observation.Trim();
        (vote, actuel, execution, demande, ajustement) = (Franc(vote), Franc(actuel), Franc(execution), Franc(demande), Franc(ajustement));

        var ligne = db.LignesBudget.SingleOrDefault(l => l.ExerciceId == exerciceId && l.EpnId == epnId && l.Code == cle.Code && l.Population == cle.Population);
        if ((ajustement != (ligne?.Ajustement ?? 0m) || observation != ligne?.Observation) && !PeutValider(epnId))
            throw new AccesRefuse(RefusAjustement);
        if (ligne is null)
        {
            ligne = new LigneBudgetSaisie { ExerciceId = exerciceId, EpnId = epnId, Code = cle.Code, Population = cle.Population };
            db.LignesBudget.Add(ligne);
        }
        (ligne.Vote, ligne.Actuel, ligne.Execution, ligne.Demande, ligne.Ajustement, ligne.Observation) =
            (vote, actuel, execution, demande, ajustement, observation);
        db.SaveChanges();
    }

    /// <summary>
    /// ABDEL (14/12) : partir du projet proposé par l'EPN. Sur chaque compte où l'EPN a une demande, l'ajustement devient
    /// Demande − Projection, de sorte que le projet retenu égale la demande ; le chargé d'étude de l'EPN y a droit.
    /// Renvoie le nombre de comptes repris. Refusé sur une fiche validée (garde de la base).
    /// </summary>
    public int ReprendreProjetEpn(int exerciceId, int epnId)
    {
        Droits.ExigerSaisie(db, epnId);
        var fiche = new ServiceFiche(db).Calculer(exerciceId, epnId).Fiche;
        var lignes = db.LignesBudget.Where(l => l.ExerciceId == exerciceId && l.EpnId == epnId && l.Demande != 0m).ToList();
        if (lignes.Count == 0) throw new ErreurMetier("L'EPN n'a pas de projet : importez-le ou saisissez la demande de l'EPN compte par compte.");
        foreach (var l in lignes)
        {
            var projection = fiche.Lignes.Single(x => x.Compte.Cle == l.Cle).Projection;
            l.Ajustement = Franc(l.Demande - projection);
            l.Observation = "Repris du projet de l'EPN";
        }
        db.SaveChanges();
        var code = db.Epns.Where(e => e.Id == epnId).Select(e => e.Code).Single();
        new ServiceJournal(db).Ecrire(ActionJournal.Modification, nameof(LigneBudgetSaisie), epnId.ToString(System.Globalization.CultureInfo.InvariantCulture), code,
            $"Projet de l'EPN repris sur {lignes.Count} compte(s)");
        return lignes.Count;
    }

    /// <summary>Remplace l'historique d'exécution : années N−5 à N−1 de l'exercice en cours (2021 à 2025 pour le projet 2027).</summary>
    public void EnregistrerHistorique(int exerciceId, int epnId, IReadOnlyList<(int Annee, decimal BudgetFinal, decimal Execution)> annees)
    {
        Droits.ExigerSaisie(db, epnId);
        var n1 = db.Exercices.Where(x => x.Id == exerciceId).Select(x => x.ExerciceN1).Single();
        var (premiere, derniere) = (n1 - 6, n1 - 2);
        if (annees.Any(a => a.Annee < premiere || a.Annee > derniere))
            throw new ErreurMetier($"L'historique d'exécution porte sur les années {premiere} à {derniere}.");
        if (annees.GroupBy(a => a.Annee).Any(g => g.Count() > 1)) throw new ErreurMetier("Chaque année ne figure qu'une fois dans l'historique.");
        if (annees.Any(a => a.BudgetFinal < 0 || a.Execution < 0)) throw new ErreurMetier("Les montants de l'historique ne peuvent pas être négatifs.");

        var existantes = db.ExecutionsAnterieures.Where(h => h.ExerciceId == exerciceId && h.EpnId == epnId).ToList();
        foreach (var h in existantes.Where(h => annees.All(a => a.Annee != h.Annee))) db.ExecutionsAnterieures.Remove(h);
        foreach (var a in annees)
        {
            var h = existantes.SingleOrDefault(x => x.Annee == a.Annee);
            if (h is null) db.ExecutionsAnterieures.Add(h = new ExecutionAnterieure { ExerciceId = exerciceId, EpnId = epnId, Annee = a.Annee });
            (h.BudgetFinal, h.Execution) = (a.BudgetFinal, a.Execution);
        }
        db.SaveChanges();
    }

    public void EnregistrerComplement(int exerciceId, int epnId, string? evenements, string? commentaire, string? priseEnCompte)
    {
        Droits.ExigerSaisie(db, epnId);
        var k = db.ComplementsFiche.SingleOrDefault(x => x.ExerciceId == exerciceId && x.EpnId == epnId);
        if (k is null) db.ComplementsFiche.Add(k = new ComplementFiche { ExerciceId = exerciceId, EpnId = epnId });
        k.Evenements = string.IsNullOrWhiteSpace(evenements) ? null : evenements.Trim();
        k.Commentaire = string.IsNullOrWhiteSpace(commentaire) ? null : commentaire.Trim();
        k.PriseEnCompte = string.IsNullOrWhiteSpace(priseEnCompte) ? null : priseEnCompte.Trim();
        db.SaveChanges();
    }

    public (IReadOnlyList<ExecutionAnterieure> Historique, ComplementFiche? Complement) Complements(int exerciceId, int epnId)
    {
        Droits.ExigerSaisie(db, epnId);
        return (db.ExecutionsAnterieures.AsNoTracking().Where(h => h.ExerciceId == exerciceId && h.EpnId == epnId).OrderBy(h => h.Annee).ToList(),
            db.ComplementsFiche.AsNoTracking().SingleOrDefault(x => x.ExerciceId == exerciceId && x.EpnId == epnId));
    }

    /// <summary>Les montants du budget sont tenus au franc près.</summary>
    private static decimal Franc(decimal m) => Math.Round(m, 0, MidpointRounding.AwayFromZero);

    private bool PeutValider(int epnId)
    {
        var code = db.Epns.Where(e => e.Id == epnId).Select(e => e.Code).Single();
        return Droits.Exiger(db).PeutValider(code);
    }
}
