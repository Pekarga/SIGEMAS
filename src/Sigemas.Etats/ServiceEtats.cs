using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees;
using Sigemas.Donnees.Securite;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;

namespace Sigemas.Etats;

/// <summary>Rassemble depuis la base tout ce que la fiche exportée affiche, et journalise les exports.</summary>
public sealed class ServiceEtats(SigemasContext db)
{
    public EtatFiche Fiche(int exerciceId, int epnId)
    {
        var resultat = new ServiceFiche(db).Calculer(exerciceId, epnId); // vérifie aussi les droits
        var session = db.Session ?? throw new AccesRefuse("Aucune session ouverte : connectez-vous avant de modifier des données.");
        var epn = db.Epns.AsNoTracking().Single(e => e.Id == epnId);
        var section = db.Sections.AsNoTracking().Single(s => s.Id == epn.SectionId);
        var programme = epn.ProgrammeId is int p ? db.Programmes.AsNoTracking().Where(x => x.Id == p).Select(x => x.Code + " " + x.Libelle).SingleOrDefault() : null;
        var parametres = db.Exercices.AsNoTracking().Where(x => x.Id == exerciceId).Select(x => x.Parametres).Single();
        var n1 = parametres.ExerciceN1;
        var (historique, complement) = new ServiceBudget(db).Complements(exerciceId, epnId);
        var justifications = db.CommentairesAlerte.AsNoTracking().Where(c => c.ExerciceId == exerciceId && c.EpnId == epnId).ToList()
            .ToDictionary(c => (c.Code, c.Cle), c => c.Texte);
        var version = new ServiceValidation(db).DerniereVersion(exerciceId, epnId);
        var statut = version?.Statut switch
        {
            null => "Non validée",
            StatutFiche.Validee => "Validée",
            StatutFiche.Rouverte => "Rouverte",
            _ => "À revoir",
        };

        return ConstructeurEtatFiche.Construire(
            new EnTete($"Section {section.Code} · {section.Libelle}", epn.Code, epn.Sigle, epn.Nom, programme, epn.Type.ToString(), n1, parametres.MoisReference),
            resultat.Fiche, resultat.Resultats,
            historique.Select(h => new ExecutionAnneeEtat(h.Annee, h.BudgetFinal, h.Execution)).ToList(),
            complement?.Evenements, complement?.Commentaire,
            new ServiceControles(db).ControlerFiche(exerciceId, epnId), justifications,
            new Identification(DateTime.Now, session.Identifiant, statut, version?.Numero, version?.Statut != StatutFiche.Validee));
    }

    /// <summary>M9 : courrier de mesures nouvelles, à partir des entrées validées de l'EPN.</summary>
    public EtatCourrier Courrier(int exerciceId, int epnId)
    {
        var fiche = Fiche(exerciceId, epnId); // droits, en-tête, compléments et identification
        var resultat = new ServiceFiche(db).Calculer(exerciceId, epnId);
        var valides = resultat.Mouvements.Where(m => m.Statut == StatutMouvement.Valide).ToList();
        var mouvements = valides.Zip(resultat.Resultats, (d, r) => new MouvementCourrier(d.NomAgent, d.Matricule, r)).ToList();
        var complement = new ServiceBudget(db).Complements(exerciceId, epnId).Complement;
        return ConstructeurCourrier.Construire(fiche.EnTete, mouvements, complement?.Commentaire, complement?.PriseEnCompte, fiche.Identification);
    }

    public void JournaliserExport(int exerciceId, int epnId, string fichier)
    {
        var code = db.Epns.AsNoTracking().Where(e => e.Id == epnId).Select(e => e.Code).Single();
        new ServiceJournal(db).Ecrire(ActionJournal.Export, "Fiche", $"{exerciceId}/{epnId}", code, Path.GetFileName(fichier));
        db.SaveChanges();
    }
}
