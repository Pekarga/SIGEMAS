using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Services;

/// <summary>M2 : ouverture et clôture des exercices.</summary>
public class ServiceExercice(SigemasContext db)
{
    /// <summary>
    /// Ouvre l'exercice N+1 : paramètres, EPN et agents copiés de l'exercice précédent le plus récent,
    /// ou paramètres initiaux s'il n'y en a pas.
    /// </summary>
    public Exercice Ouvrir(int exerciceN1)
    {
        Droits.Exiger(db); // chargé d'étude sur son poste ou chef d'équipe
        if (db.Exercices.Any(c => c.ExerciceN1 == exerciceN1))
            throw new ErreurMetier($"L'exercice {exerciceN1} existe déjà.");

        var precedente = db.Exercices.AsNoTracking()
            .Where(c => c.ExerciceN1 < exerciceN1)
            .OrderByDescending(c => c.ExerciceN1)
            .FirstOrDefault();

        using var transaction = db.Database.BeginTransaction();
        var exercice = new Exercice
        {
            ExerciceN1 = exerciceN1,
            Statut = StatutExercice.Ouvert,
            Parametres = precedente?.Parametres.PourExercice(exerciceN1) ?? ParametresExercice.Initiaux(exerciceN1),
        };
        db.Exercices.Add(exercice);
        db.SaveChanges();

        if (precedente is not null) CopierEpnEtAgents(precedente.Id, exercice.Id);

        transaction.Commit();
        return exercice;
    }

    /// <summary>Codes des EPN dont la fiche n'est pas validée : la clôture les fige en l'état (mouvements avec pièce seulement).</summary>
    public IReadOnlyList<string> FichesNonValidees(int exerciceId)
    {
        Droits.Exiger(db);
        var dernieres = db.VersionsFiche.AsNoTracking().Where(v => v.ExerciceId == exerciceId).AsEnumerable()
            .GroupBy(v => v.EpnId).ToDictionary(g => g.Key, g => g.MaxBy(v => v.Numero)!.Statut);
        return db.Epns.AsNoTracking().Where(e => e.ExerciceId == exerciceId).AsEnumerable()
            .Where(e => !dernieres.TryGetValue(e.Id, out var statut) || statut != StatutFiche.Validee)
            .Select(e => e.Code).Order(StringComparer.Ordinal).ToList();
    }

    public void Cloturer(int exerciceId)
    {
        Droits.ExigerChefEquipe(db);
        var exercice = db.Exercices.SingleOrDefault(c => c.Id == exerciceId)
            ?? throw new ErreurMetier($"Exercice {exerciceId} introuvable.");
        if (exercice.Statut == StatutExercice.Clos) return;
        // ADR-002 : les fiches sont figées dans la même opération que la clôture.
        var maintenant = db.Horloge.GetUtcNow().UtcDateTime;
        var sections = db.Sections.AsNoTracking().ToDictionary(s => s.Id);
        foreach (var e in db.Epns.AsNoTracking().Where(x => x.ExerciceId == exerciceId).ToList())
        {
            var fiche = new ServiceFiche(db).Calculer(exerciceId, e.Id).Fiche;
            var lignes = fiche.Lignes.Where(l => l.Vote != 0 || l.Actuel != 0 || l.Execution != 0 || l.Sorties != 0 || l.Entrees != 0 || l.Ajustement != 0 || l.Demande != 0)
                .Select(l => new LigneFigee(l.Compte.Cle.Code, l.Compte.Cle.Population, l.Compte.Libelle, l.Vote, l.Actuel, l.Execution,
                    l.Sorties, l.Entrees, l.Ajustement, l.Projet, l.Demande)).ToList();
            db.FichesFigees.Add(new FicheFigee
            {
                ExerciceId = exerciceId, EpnId = e.Id, CodeEpn = e.Code, Sigle = e.Sigle, CodeSection = sections[e.SectionId].Code,
                LibelleSection = sections[e.SectionId].Libelle, LignesJson = JsonSerializer.Serialize(lignes, SigemasContext.OptionsJson), FigeeLe = maintenant,
            });
        }
        exercice.Statut = StatutExercice.Clos;
        db.SaveChanges();
    }

    /// <summary>
    /// Change les paramètres d'un exercice ouvert. CI-15 : les fiches déjà validées passent « à revoir »
    /// (leur version garde les paramètres d'origine). Renvoie les codes des EPN concernés.
    /// </summary>
    public IReadOnlyList<string> ModifierParametres(int exerciceId, ParametresExercice nouveaux)
    {
        Droits.Exiger(db);
        var exercice = db.Exercices.SingleOrDefault(c => c.Id == exerciceId)
            ?? throw new ErreurMetier($"Exercice {exerciceId} introuvable.");
        if (nouveaux.ExerciceN1 != exercice.ExerciceN1)
            throw new ErreurMetier("Les paramètres doivent porter sur l'exercice choisi.");
        exercice.Parametres = nouveaux;
        var dernieres = db.VersionsFiche.Where(v => v.ExerciceId == exerciceId).AsEnumerable()
            .GroupBy(v => v.EpnId).Select(g => g.MaxBy(v => v.Numero)!)
            .Where(v => v.Statut == StatutFiche.Validee).ToList();
        foreach (var v in dernieres) v.Statut = StatutFiche.ARevoir;
        db.SaveChanges();
        var ids = dernieres.Select(v => v.EpnId).ToList();
        return db.Epns.AsNoTracking().Where(e => ids.Contains(e.Id)).Select(e => e.Code).OrderBy(c => c).ToList();
    }

    private void CopierEpnEtAgents(int source, int cible)
    {
        var epns = db.Epns.AsNoTracking().Where(e => e.ExerciceId == source).ToList();
        foreach (var ancien in epns)
        {
            var nouvel = new Epn
            {
                ExerciceId = cible, Sigle = ancien.Sigle, Code = ancien.Code, Nom = ancien.Nom, Type = ancien.Type,
                SectionId = ancien.SectionId, ProgrammeId = ancien.ProgrammeId, ChargeEtude = ancien.ChargeEtude,
                TauxInteressement = ancien.TauxInteressement,
                CodeSigobe = ancien.CodeSigobe,
            };
            db.Epns.Add(nouvel);
            db.SaveChanges();

            var agents = db.Agents.AsNoTracking().Where(a => a.EpnId == ancien.Id).ToList();
            db.Agents.AddRange(agents.Select(a => new Agent
            {
                ExerciceId = cible, EpnId = nouvel.Id, Matricule = a.Matricule, Nom = a.Nom, Emploi = a.Emploi,
                Categorie = a.Categorie, Indice = a.Indice, SoldeBase = a.SoldeBase, Its = a.Its,
                BrutImposable = a.BrutImposable, Indemnites = [.. a.Indemnites],
            }));
            db.SaveChanges();
        }
    }
}
