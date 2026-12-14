using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Services;

/// <summary>Listes de travail (exercices, EPN accessibles, nomenclature) et ajout manuel d'un EPN.</summary>
public sealed class ServiceReferentiels(SigemasContext db)
{
    public IReadOnlyList<Exercice> Exercices()
        => db.Exercices.AsNoTracking().OrderByDescending(c => c.ExerciceN1).ToList();

    /// <summary>EPN de l'exercice que la session peut traiter (les siens pour le chargé d'étude, tous pour le chef d'équipe).</summary>
    public IReadOnlyList<Epn> EpnAccessibles(int exerciceId)
    {
        var session = Droits.Exiger(db);
        return db.Epns.AsNoTracking().Where(e => e.ExerciceId == exerciceId).OrderBy(e => e.Code).AsEnumerable()
            .Where(e => session.PeutSaisir(e.Code)).ToList();
    }

    /// <summary>Tous les EPN de l'exercice sur ce poste (référentiel), en lecture : le chargé d'étude y choisit ceux qu'il prend en charge.</summary>
    public IReadOnlyList<Epn> EpnDuPoste(int exerciceId)
    {
        Droits.Exiger(db);
        return db.Epns.AsNoTracking().Where(e => e.ExerciceId == exerciceId).OrderBy(e => e.Code).ToList();
    }

    /// <summary>Le chargé d'étude prend en charge un EPN du référentiel de son poste : il entre dans son périmètre.</summary>
    public void PrendreEnCharge(int epnId)
    {
        var session = Droits.Exiger(db);
        var code = db.Epns.Where(e => e.Id == epnId).Select(e => e.Code).SingleOrDefault() ?? throw new ErreurMetier("EPN introuvable.");
        if (!db.Affectations.Any(a => a.UtilisateurId == session.UtilisateurId && a.CodeEpn == code))
        {
            db.Affectations.Add(new Affectation { UtilisateurId = session.UtilisateurId, CodeEpn = code });
            db.SaveChanges();
        }
        session.AjouterEpn(code);
    }

    public Epn AjouterEpn(int exerciceId, string codeSection, string libelleSection, string code, string sigle, string nom, TypeEpn type, string? chargeEtude = null, string? codeSigobe = null)
        => AjouterEpn(exerciceId, codeSection, libelleSection, code, sigle, nom, type, chargeEtude, codeSigobe, prendreEnCharge: true);

    internal Epn AjouterEpn(int exerciceId, string codeSection, string libelleSection, string code, string sigle, string nom, TypeEpn type, string? chargeEtude, string? codeSigobe, bool prendreEnCharge)
    {
        // Le chargé d'étude ajoute sur son poste les EPN qu'il a en charge : ils lui sont affectés d'office.
        var session = Droits.Exiger(db);
        if (new[] { codeSection, code, nom }.Any(string.IsNullOrWhiteSpace))
            throw new ErreurMetier("Le code de section, le code et le nom de l'EPN sont obligatoires.");
        code = code.Trim().ToUpperInvariant();
        if (!db.Exercices.Any(c => c.Id == exerciceId)) throw new ErreurMetier($"Exercice {exerciceId} introuvable.");
        if (db.Epns.Any(e => e.ExerciceId == exerciceId && e.Code == code))
            throw new ErreurMetier($"L'EPN {code} existe déjà dans cet exercice.");
        var section = SectionPour(codeSection, libelleSection);
        var epn = new Epn
        {
            ExerciceId = exerciceId, SectionId = section.Id, Code = code, Sigle = string.IsNullOrWhiteSpace(sigle) ? code : sigle.Trim(),
            Nom = nom.Trim(), Type = type, ChargeEtude = string.IsNullOrWhiteSpace(chargeEtude) ? null : chargeEtude.Trim(),
            CodeSigobe = string.IsNullOrWhiteSpace(codeSigobe) ? null : codeSigobe.Trim(),
        };
        db.Epns.Add(epn);
        if (prendreEnCharge && !session.GereLePoste && !db.Affectations.Any(a => a.UtilisateurId == session.UtilisateurId && a.CodeEpn == code))
            db.Affectations.Add(new Affectation { UtilisateurId = session.UtilisateurId, CodeEpn = code });
        db.SaveChanges();
        if (prendreEnCharge) session.AjouterEpn(code);
        return epn;
    }

    /// <summary>Modifie la fiche d'identité d'un EPN (chef d'équipe, ou chargé d'étude pour ses EPN). Un changement de code suit les affectations.</summary>
    public void ModifierEpn(int epnId, string codeSection, string libelleSection, string code, string sigle, string nom, TypeEpn type, string? chargeEtude, string? codeSigobe = null)
    {
        Droits.ExigerSaisie(db, epnId);
        var session = Droits.Exiger(db);
        if (new[] { codeSection, code, nom }.Any(string.IsNullOrWhiteSpace))
            throw new ErreurMetier("Le code de section, le code et le nom de l'EPN sont obligatoires.");
        var epn = db.Epns.SingleOrDefault(e => e.Id == epnId) ?? throw new ErreurMetier("EPN introuvable.");
        code = code.Trim().ToUpperInvariant();
        var ancienCode = epn.Code;
        if (code != ancienCode && db.Epns.Any(e => e.ExerciceId == epn.ExerciceId && e.Code == code))
            throw new ErreurMetier($"L'EPN {code} existe déjà dans cet exercice.");
        var section = SectionPour(codeSection, libelleSection);
        epn.SectionId = section.Id;
        epn.Code = code;
        epn.Sigle = string.IsNullOrWhiteSpace(sigle) ? code : sigle.Trim();
        epn.Nom = nom.Trim();
        epn.Type = type;
        epn.ChargeEtude = string.IsNullOrWhiteSpace(chargeEtude) ? null : chargeEtude.Trim();
        if (codeSigobe is not null) epn.CodeSigobe = codeSigobe.Trim().Length == 0 ? null : codeSigobe.Trim(); // null : inchangé
        if (code != ancienCode)
        {
            var codeEncoreUtilise = db.Epns.Any(e => e.Id != epnId && e.Code == ancienCode);
            foreach (var a in db.Affectations.Where(a => a.CodeEpn == ancienCode).ToList())
            {
                if (!db.Affectations.Any(x => x.UtilisateurId == a.UtilisateurId && x.CodeEpn == code))
                    db.Affectations.Add(new Affectation { UtilisateurId = a.UtilisateurId, CodeEpn = code });
                if (!codeEncoreUtilise) db.Affectations.Remove(a);
            }
            if (session.Epn.Contains(ancienCode)) session.AjouterEpn(code);
        }
        db.SaveChanges();
    }

    /// <summary>Supprime un EPN saisi par erreur (chef d'équipe, ou chargé d'étude pour ses EPN), seulement s'il n'a encore ni agent ni saisie.</summary>
    public void SupprimerEpn(int epnId)
    {
        Droits.ExigerSaisie(db, epnId);
        var epn = db.Epns.SingleOrDefault(e => e.Id == epnId) ?? throw new ErreurMetier("EPN introuvable.");
        if (db.Agents.Any(a => a.EpnId == epnId) || db.Mouvements.Any(m => m.EpnId == epnId) || db.LignesBudget.Any(l => l.EpnId == epnId)
            || db.VersionsFiche.Any(v => v.EpnId == epnId) || db.CommentairesAlerte.Any(c => c.EpnId == epnId))
            throw new ErreurMetier($"L'EPN {epn.Code} a déjà des agents ou des saisies : il ne peut pas être supprimé.");
        db.Epns.Remove(epn);
        db.SaveChanges();
    }

    private Section SectionPour(string codeSection, string libelleSection)
    {
        codeSection = codeSection.Trim();
        var section = db.Sections.SingleOrDefault(s => s.Code == codeSection);
        if (section is not null)
        {
            if (!string.IsNullOrWhiteSpace(libelleSection) && section.Libelle != libelleSection.Trim()) section.Libelle = libelleSection.Trim();
            return section;
        }
        if (string.IsNullOrWhiteSpace(libelleSection)) throw new ErreurMetier($"La section {codeSection} est nouvelle : indiquez son libellé.");
        section = db.Sections.Add(new Section { Code = codeSection, Libelle = libelleSection.Trim() }).Entity;
        db.SaveChanges();
        return section;
    }

    public IReadOnlyList<Compte> Nomenclature() => db.Comptes.AsNoTracking().OrderBy(c => c.Ordre).ToList();
}
