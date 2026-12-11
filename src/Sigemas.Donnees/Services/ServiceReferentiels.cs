using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Services;

/// <summary>Listes de travail (campagnes, EPN accessibles, nomenclature) et ajout manuel d'un EPN.</summary>
public sealed class ServiceReferentiels(SigemasContext db)
{
    public IReadOnlyList<Campagne> Campagnes()
        => db.Campagnes.AsNoTracking().OrderByDescending(c => c.ExerciceN1).ToList();

    /// <summary>EPN de la campagne que la session peut traiter (les siens, ceux de son équipe, ou tous pour l'administrateur).</summary>
    public IReadOnlyList<Epn> EpnAccessibles(int campagneId)
    {
        var session = Droits.Exiger(db);
        return db.Epns.AsNoTracking().Where(e => e.CampagneId == campagneId).OrderBy(e => e.Code).AsEnumerable()
            .Where(e => session.PeutSaisir(e.Code)).ToList();
    }

    public Epn AjouterEpn(int campagneId, string codeSection, string libelleSection, string code, string sigle, string nom, TypeEpn type)
    {
        Droits.ExigerAdministrateur(db);
        if (new[] { codeSection, code, nom }.Any(string.IsNullOrWhiteSpace))
            throw new ErreurMetier("Le code de section, le code et le nom de l'EPN sont obligatoires.");
        code = code.Trim().ToUpperInvariant();
        if (!db.Campagnes.Any(c => c.Id == campagneId)) throw new ErreurMetier($"Campagne {campagneId} introuvable.");
        if (db.Epns.Any(e => e.CampagneId == campagneId && e.Code == code))
            throw new ErreurMetier($"L'EPN {code} existe déjà dans cette campagne.");
        codeSection = codeSection.Trim();
        var section = db.Sections.SingleOrDefault(s => s.Code == codeSection);
        if (section is null)
        {
            if (string.IsNullOrWhiteSpace(libelleSection)) throw new ErreurMetier($"La section {codeSection} est nouvelle : indiquez son libellé.");
            section = db.Sections.Add(new Section { Code = codeSection, Libelle = libelleSection.Trim() }).Entity;
            db.SaveChanges();
        }
        var epn = new Epn
        {
            CampagneId = campagneId, SectionId = section.Id, Code = code, Sigle = string.IsNullOrWhiteSpace(sigle) ? code : sigle.Trim(),
            Nom = nom.Trim(), Type = type,
        };
        db.Epns.Add(epn);
        db.SaveChanges();
        return epn;
    }

    public IReadOnlyList<Compte> Nomenclature() => db.Comptes.AsNoTracking().OrderBy(c => c.Ordre).ToList();
}
