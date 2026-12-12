using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Noyau;
using Sigemas.Noyau.Fiches;

namespace Sigemas.Donnees.Services;

public enum AxeComparaison { Epn, Section, Compte }

/// <summary>Montants d'un compte d'un EPN pour un exercice.</summary>
public sealed record MontantEpn(string CodeEpn, string Sigle, string CodeSection, string LibelleSection, CleCompte Compte, string LibelleCompte, MontantsCompares Montants);

public sealed record ResultatComparaison(int ExerciceA, int ExerciceB, AxeComparaison Axe, string? Filtre, decimal Seuil,
    IReadOnlyList<LigneComparaison> Lignes, LigneComparaison Total);

/// <summary>M11 : historique des exercices (montants figés à la clôture) et comparaison d'un exercice à l'autre.</summary>
public sealed class ServiceHistorique(SigemasContext db)
{
    /// <summary>
    /// Montants par EPN et par compte : figés pour un exercice clos, recalculés pour un exercice ouvert.
    /// Limité aux EPN que l'utilisateur peut traiter (et à un EPN si <paramref name="codeEpn"/> est donné).
    /// </summary>
    public IReadOnlyList<MontantEpn> Montants(int exerciceId, string? codeEpn = null)
    {
        var session = Droits.Exiger(db);
        var exercice = db.Exercices.AsNoTracking().Single(x => x.Id == exerciceId);
        var figees = db.FichesFigees.AsNoTracking().Where(f => f.ExerciceId == exerciceId && (codeEpn == null || f.CodeEpn == codeEpn)).ToList();
        if (exercice.Statut == StatutExercice.Clos && figees.Count > 0)
            return figees.Where(f => session.PeutSaisir(f.CodeEpn))
                .SelectMany(f => JsonSerializer.Deserialize<List<LigneFigee>>(f.LignesJson, SigemasContext.OptionsJson)!
                    .Select(l => new MontantEpn(f.CodeEpn, f.Sigle, f.CodeSection, f.LibelleSection, new CleCompte(l.Code, l.Population), l.Libelle,
                        new MontantsCompares(l.Actuel, l.Sorties, l.Entrees, l.Ajustement))))
                .ToList();

        var sections = db.Sections.AsNoTracking().ToDictionary(s => s.Id);
        var resultat = new List<MontantEpn>();
        foreach (var e in db.Epns.AsNoTracking().Where(x => x.ExerciceId == exerciceId && (codeEpn == null || x.Code == codeEpn)).ToList()
                     .Where(x => session.PeutSaisir(x.Code)))
        {
            var s = sections[e.SectionId];
            resultat.AddRange(new ServiceFiche(db).Calculer(exerciceId, e.Id).Fiche.Lignes
                .Where(l => l.Actuel != 0 || l.Sorties != 0 || l.Entrees != 0 || l.Ajustement != 0)
                .Select(l => new MontantEpn(e.Code, e.Sigle, s.Code, s.Libelle, l.Compte.Cle, l.Compte.Libelle,
                    new MontantsCompares(l.Actuel, l.Sorties, l.Entrees, l.Ajustement))));
        }
        return resultat;
    }

    /// <param name="filtre">Code d'un EPN ou d'une section, ou null pour tout le périmètre.</param>
    public ResultatComparaison Comparer(int exerciceA, int exerciceB, AxeComparaison axe, string? filtre)
    {
        var n1A = db.Exercices.AsNoTracking().Where(x => x.Id == exerciceA).Select(x => x.ExerciceN1).Single();
        var b = db.Exercices.AsNoTracking().Single(x => x.Id == exerciceB);
        IEnumerable<(string, string, MontantsCompares)> Cles(int exercice) => Montants(exercice)
            .Where(m => filtre is null || m.CodeEpn == filtre || m.CodeSection == filtre)
            .Select(m => axe switch
            {
                AxeComparaison.Epn => (m.CodeEpn, m.Sigle, m.Montants),
                AxeComparaison.Section => (m.CodeSection, m.LibelleSection, m.Montants),
                _ => (m.Compte.ToString(), m.LibelleCompte, m.Montants),
            });
        var seuil = b.Parametres.SeuilVariation;
        var lignes = ConstructeurComparaison.Comparer(Cles(exerciceA), Cles(exerciceB), seuil);
        return new ResultatComparaison(n1A, b.ExerciceN1, axe, filtre, seuil, lignes, ConstructeurComparaison.Total(lignes, seuil));
    }

    /// <summary>Trace l'export d'une comparaison (CI-14).</summary>
    public void JournaliserExport(int exerciceId, string fichier)
    {
        Droits.Exiger(db);
        new ServiceJournal(db).Ecrire(ActionJournal.Export, "Comparaison", exerciceId.ToString(), null, Path.GetFileName(fichier));
        db.SaveChanges();
    }

    /// <summary>CI-12 : projet total de l'EPN dans l'exercice précédent, ou null s'il n'existait pas.</summary>
    public (int ExerciceN1, decimal Projet)? ProjetPrecedent(int exerciceId, string codeEpn)
    {
        var n1 = db.Exercices.AsNoTracking().Where(x => x.Id == exerciceId).Select(x => x.ExerciceN1).Single();
        var precedent = db.Exercices.AsNoTracking().Where(x => x.ExerciceN1 < n1).OrderByDescending(x => x.ExerciceN1).FirstOrDefault();
        if (precedent is null || !db.Epns.Any(e => e.ExerciceId == precedent.Id && e.Code == codeEpn)) return null;
        return (precedent.ExerciceN1, Montants(precedent.Id, codeEpn).Sum(m => m.Montants.Projet));
    }
}
