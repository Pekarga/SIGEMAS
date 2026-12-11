using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Services;

/// <summary>M2 : ouverture et clôture des campagnes.</summary>
public class ServiceCampagne(SigemasContext db)
{
    /// <summary>
    /// Ouvre la campagne de l'exercice N+1 : paramètres, EPN et agents copiés de la campagne précédente la plus récente,
    /// ou paramètres initiaux s'il n'y en a pas.
    /// </summary>
    public Campagne Ouvrir(int exerciceN1)
    {
        Droits.ExigerAdministrateur(db);
        if (db.Campagnes.Any(c => c.ExerciceN1 == exerciceN1))
            throw new ErreurMetier($"La campagne {exerciceN1} existe déjà.");

        var precedente = db.Campagnes.AsNoTracking()
            .Where(c => c.ExerciceN1 < exerciceN1)
            .OrderByDescending(c => c.ExerciceN1)
            .FirstOrDefault();

        using var transaction = db.Database.BeginTransaction();
        var campagne = new Campagne
        {
            ExerciceN1 = exerciceN1,
            Statut = StatutCampagne.Ouverte,
            Parametres = precedente?.Parametres.PourExercice(exerciceN1) ?? ParametresCampagne.Initiaux(exerciceN1),
        };
        db.Campagnes.Add(campagne);
        db.SaveChanges();

        if (precedente is not null) CopierEpnEtAgents(precedente.Id, campagne.Id);

        transaction.Commit();
        return campagne;
    }

    public void Cloturer(int campagneId)
    {
        Droits.ExigerAdministrateur(db);
        var campagne = db.Campagnes.SingleOrDefault(c => c.Id == campagneId)
            ?? throw new ErreurMetier($"Campagne {campagneId} introuvable.");
        if (campagne.Statut == StatutCampagne.Cloturee) return;
        campagne.Statut = StatutCampagne.Cloturee;
        db.SaveChanges();
    }

    /// <summary>
    /// Change les paramètres d'une campagne ouverte. CI-15 : les fiches déjà validées passent « à revoir »
    /// (leur version garde les paramètres d'origine). Renvoie les codes des EPN concernés.
    /// </summary>
    public IReadOnlyList<string> ModifierParametres(int campagneId, ParametresCampagne nouveaux)
    {
        Droits.ExigerAdministrateur(db);
        var campagne = db.Campagnes.SingleOrDefault(c => c.Id == campagneId)
            ?? throw new ErreurMetier($"Campagne {campagneId} introuvable.");
        if (nouveaux.ExerciceN1 != campagne.ExerciceN1)
            throw new ErreurMetier("Les paramètres doivent porter sur l'exercice de la campagne.");
        campagne.Parametres = nouveaux;
        var dernieres = db.VersionsFiche.Where(v => v.CampagneId == campagneId).AsEnumerable()
            .GroupBy(v => v.EpnId).Select(g => g.MaxBy(v => v.Numero)!)
            .Where(v => v.Statut == StatutFiche.Validee).ToList();
        foreach (var v in dernieres) v.Statut = StatutFiche.ARevoir;
        db.SaveChanges();
        var ids = dernieres.Select(v => v.EpnId).ToList();
        return db.Epns.AsNoTracking().Where(e => ids.Contains(e.Id)).Select(e => e.Code).OrderBy(c => c).ToList();
    }

    private void CopierEpnEtAgents(int source, int cible)
    {
        var epns = db.Epns.AsNoTracking().Where(e => e.CampagneId == source).ToList();
        foreach (var ancien in epns)
        {
            var nouvel = new Epn
            {
                CampagneId = cible, Sigle = ancien.Sigle, Code = ancien.Code, Nom = ancien.Nom, Type = ancien.Type,
                SectionId = ancien.SectionId, ProgrammeId = ancien.ProgrammeId, ChargeEtude = ancien.ChargeEtude,
            };
            db.Epns.Add(nouvel);
            db.SaveChanges();

            var agents = db.Agents.AsNoTracking().Where(a => a.EpnId == ancien.Id).ToList();
            db.Agents.AddRange(agents.Select(a => new Agent
            {
                CampagneId = cible, EpnId = nouvel.Id, Matricule = a.Matricule, Nom = a.Nom, Emploi = a.Emploi,
                Categorie = a.Categorie, Indice = a.Indice, SoldeBase = a.SoldeBase, Its = a.Its,
                BrutImposable = a.BrutImposable, Indemnites = [.. a.Indemnites],
            }));
            db.SaveChanges();
        }
    }
}
