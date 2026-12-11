using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Noyau;
using Sigemas.Noyau.Controles;

namespace Sigemas.Donnees.Services;

/// <summary>Contrôles internes de saisie (section 7) : CI-01 bloquant, CI-03, CI-04 et CI-05 en alerte.</summary>
public sealed class ServiceControles(SigemasContext db)
{
    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

    private static readonly HashSet<TypeMouvement> TypesAvecAgent =
    [
        TypeMouvement.GlissementCategoriel, TypeMouvement.Avancement, TypeMouvement.Retraite,
        TypeMouvement.Deces, TypeMouvement.MiseADisposition, TypeMouvement.TransfertSolde,
    ];

    /// <summary>CI-01 : refuse la saisie (agent manquant, date d'effet avant le 01/01/N−5).</summary>
    internal static void ControlerAjout(ParametresExercice p, int? agentId, Mouvement m)
    {
        // Un montant forfaitaire (montant global communiqué par la Solde, par exemple) ne concerne pas un agent précis.
        if (agentId is null && TypesAvecAgent.Contains(m.Type) && m is not MontantForfaitaire)
            throw new ErreurMetier("Choisissez l'agent concerné par ce mouvement.");
        var limite = new DateOnly(p.ExerciceN1 - 6, 1, 1);
        if (m.DateEffet < limite)
            throw new ErreurMetier($"La date d'effet est antérieure au {limite:dd/MM/yyyy}.");
    }

    /// <summary>Alertes sur les mouvements non annulés d'un EPN.</summary>
    public IReadOnlyList<Anomalie> ControlerMouvements(int exerciceId, int epnId)
    {
        Droits.ExigerSaisie(db, epnId);
        var p = db.Exercices.AsNoTracking().Single(c => c.Id == exerciceId).Parametres;
        var mouvements = db.Mouvements.AsNoTracking()
            .Where(m => m.ExerciceId == exerciceId && m.EpnId == epnId && m.Statut != StatutMouvement.Annule)
            .OrderBy(m => m.Id).ToList()
            .Select(s => (Saisi: s, Noyau: s.VersNoyau())).ToList();
        var anomalies = new List<Anomalie>();

        foreach (var groupe in mouvements.Where(x => x.Saisi.AgentId is not null)
                     .GroupBy(x => (x.Saisi.AgentId, x.Saisi.Type, x.Noyau.DateEffet)).Where(g => g.Count() > 1))
            anomalies.AddRange(groupe.Select(x => Alerte("CI-03", "Doublon possible : même agent, même type, même date d'effet.", x.Saisi.Id)));

        foreach (var (s, m) in mouvements.Where(x => x.Saisi.AgentId is not null && x.Saisi.Sens == Sens.Entree))
            if (mouvements.Any(d => d.Saisi.AgentId == s.AgentId && d.Saisi.Type is TypeMouvement.Retraite or TypeMouvement.Deces
                                    && d.Noyau.DateEffet < m.DateEffet))
                anomalies.Add(Alerte("CI-04", "Entrée après la sortie de l'agent (retraite ou décès).", s.Id));

        foreach (var (s, m) in mouvements)
        {
            var bulletin = m switch { ChangementIndice c => c.Bulletin, SituationAgent a => a.Bulletin, _ => null };
            if (bulletin is null || (bulletin.Ratio >= p.RatioMin && bulletin.Ratio <= p.RatioMax)) continue;
            anomalies.Add(Alerte("CI-05", string.Create(Fr,
                $"Ratio d'imposition {bulletin.Ratio * 100:0.0} % hors de la plage {p.RatioMin * 100:0} % à {p.RatioMax * 100:0} %."), s.Id));
        }
        // CI-02 : nouvel indice présent dans la grille de la catégorie (lettre du grade). Alerte et non blocage tant que
        // les grilles particulières (enseignants, santé, magistrats…) ne sont pas chargées ; sans grille, pas de contrôle.
        var grades = db.IndicesGrille.AsNoTracking().Select(g => new { g.Grade, g.Indice }).ToList();
        if (grades.Count > 0)
            foreach (var (s, m) in mouvements)
                if (m is ChangementIndice ci && ci.Categorie != Categorie.Autre
                    && !grades.Any(g => g.Grade.StartsWith(ci.Categorie.ToString(), StringComparison.Ordinal) && g.Indice == ci.NouvelIndice))
                    anomalies.Add(Alerte("CI-02", $"Indice {ci.NouvelIndice} absent de la grille de la catégorie {ci.Categorie}.", s.Id));
        return anomalies;
    }

    /// <summary>Contrôles de saisie puis contrôles de la fiche calculée sur les mouvements validés.</summary>
    public IReadOnlyList<Anomalie> ControlerFiche(int exerciceId, int epnId)
    {
        var saisie = ControlerMouvements(exerciceId, epnId);
        var p = db.Exercices.AsNoTracking().Single(c => c.Id == exerciceId).Parametres;
        var r = new ServiceFiche(db).Calculer(exerciceId, epnId);
        var anomalies = new List<Anomalie>([.. saisie, .. ControlesFiche.Evaluer(r.Fiche, r.Resultats, p)]);

        // CI-12 : écart avec le projet de l'exercice précédent au-delà du seuil.
        var code = db.Epns.AsNoTracking().Where(e => e.Id == epnId).Select(e => e.Code).Single();
        if (new ServiceHistorique(db).ProjetPrecedent(exerciceId, code) is ({ } annee, var precedent) && precedent != 0m)
        {
            var variation = (r.Fiche.TotalGeneral.Projet - precedent) / precedent;
            if (Math.Abs(variation) > p.SeuilVariation)
                anomalies.Add(new Anomalie("CI-12", NiveauControle.Alerte, string.Create(Fr,
                    $"Projet total {variation * 100:+0.0;-0.0} % par rapport au projet {annee} ({precedent:N0})."), "EPN:N-1"));
        }
        return anomalies;
    }

    private static Anomalie Alerte(string code, string message, int mouvementId)
        => new(code, NiveauControle.Alerte, message, $"M:{mouvementId}");
}
