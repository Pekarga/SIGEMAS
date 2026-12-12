using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Noyau;
using Sigemas.Noyau.Calcul;
using Sigemas.Noyau.Fiches;

namespace Sigemas.Donnees.Services;

/// <summary>Ligne du détail des mouvements d'un EPN.</summary>
public sealed record DetailMouvement(
    int MouvementId, string? NomAgent, string? Matricule, TypeMouvement Type, Sens Sens, StatutMouvement Statut,
    decimal Rappel, decimal Encours, decimal Total);

/// <param name="Resultats">Calculs des seuls mouvements validés, ceux qui composent la fiche.</param>
public sealed record ResultatFiche(FicheBudgetaire Fiche, IReadOnlyList<DetailMouvement> Mouvements, IReadOnlyList<ResultatMouvement> Resultats);

/// <summary>
/// M7/M8 : calcule la fiche budgétaire d'un EPN à partir de la base. Lecture seule.
/// Seuls les mouvements validés (avec pièce justificative) comptent dans la fiche ;
/// les brouillons figurent dans le détail, avec leur coût, pour que le chargé d'étude les voie.
/// </summary>
public class ServiceFiche(SigemasContext db)
{
    public ResultatFiche Calculer(int exerciceId, int epnId)
    {
        Droits.ExigerSaisie(db, epnId);
        var parametres = db.Exercices.AsNoTracking().Where(c => c.Id == exerciceId).Select(c => c.Parametres).Single();
        var nomenclature = db.Comptes.AsNoTracking().AsEnumerable().Select(c => c.VersNoyau()).ToList();
        var budgets = db.LignesBudget.AsNoTracking()
            .Where(l => l.ExerciceId == exerciceId && l.EpnId == epnId)
            .AsEnumerable()
            .ToDictionary(l => l.Cle, l => l.VersNoyau());
        var agents = db.Agents.AsNoTracking()
            .Where(a => a.EpnId == epnId)
            .Select(a => new { a.Id, a.Nom, a.Matricule })
            .ToDictionary(a => a.Id);
        var saisis = db.Mouvements.AsNoTracking()
            .Where(m => m.ExerciceId == exerciceId && m.EpnId == epnId)
            .OrderBy(m => m.Id)
            .ToList();

        var resultats = new List<ResultatMouvement>(saisis.Count);
        var details = new List<DetailMouvement>(saisis.Count);
        foreach (var s in saisis)
        {
            var r = MoteurCalcul.Calculer(s.VersNoyau(), parametres);
            if (s.Statut == StatutMouvement.Valide) resultats.Add(r);
            var agent = s.AgentId is int id && agents.TryGetValue(id, out var a) ? a : null;
            details.Add(new DetailMouvement(s.Id, agent?.Nom, agent?.Matricule, s.Type, s.Sens, s.Statut,
                r.Rappel.Total, r.Encours.Total, r.Total.Total));
        }

        return new ResultatFiche(Consolidation.Construire(nomenclature, budgets, resultats), details, resultats);
    }
}
