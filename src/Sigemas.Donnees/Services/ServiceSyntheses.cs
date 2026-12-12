using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Noyau;
using Sigemas.Noyau.Controles;
using Sigemas.Noyau.Fiches;

namespace Sigemas.Donnees.Services;

/// <summary>Anomalie d'une fiche EPN reprise dans l'état « Anomalies » du récapitulatif.</summary>
public sealed record AnomalieRecap(string CodeEpn, Anomalie Anomalie, string? Justification);

/// <param name="National">Vrai quand le récapitulatif couvre tous les EPN de l'exercice.</param>
/// <param name="MoisReference">Mois de l'exécution N retenue (5 ou 6), base de l'estimation au 31/12.</param>
public sealed record DonneesRecap(int ExerciceN1, bool National, string? Section, Recap Recap, IReadOnlyList<AnomalieRecap> Anomalies, Cadrage? Cadrage,
    int MoisReference = 6);

/// <summary>M10 : synthèse par ministère, récapitulatif des EPN accessibles à l'utilisateur et cadrage de l'exercice.</summary>
public sealed class ServiceSyntheses(SigemasContext db)
{
    /// <summary>Comptes financés sur ressources propres de l'EPN.</summary>
    public static readonly IReadOnlySet<string> ComptesRessourcesPropres = new HashSet<string> { "665950", "665960" };

    public DonneesRecap Recapitulatif(int exerciceId, int? sectionId)
    {
        var session = Droits.Exiger(db);
        var n1 = db.Exercices.AsNoTracking().Where(x => x.Id == exerciceId).Select(x => x.ExerciceN1).Single();
        var sections = db.Sections.AsNoTracking().ToDictionary(s => s.Id);
        var tous = db.Epns.AsNoTracking().Where(e => e.ExerciceId == exerciceId).ToList();
        var epns = tous.Where(e => session.PeutSaisir(e.Code) && (sectionId is null || e.SectionId == sectionId)).ToList();

        var lignes = new List<(string, string, LigneRecap)>();
        var anomalies = new List<AnomalieRecap>();
        foreach (var e in epns)
        {
            var fiche = new ServiceFiche(db).Calculer(exerciceId, e.Id).Fiche;
            var t = fiche.TotalGeneral;
            var rp = fiche.Lignes.Where(l => ComptesRessourcesPropres.Contains(l.Compte.Cle.Code)).Sum(l => l.Projet);
            var version = db.VersionsFiche.AsNoTracking().Where(v => v.ExerciceId == exerciceId && v.EpnId == e.Id)
                .OrderByDescending(v => v.Numero).FirstOrDefault();
            var complement = db.ComplementsFiche.AsNoTracking().SingleOrDefault(x => x.ExerciceId == exerciceId && x.EpnId == e.Id);
            var section = sections[e.SectionId];
            lignes.Add((section.Code, section.Libelle, new LigneRecap(0, e.Code, e.Sigle, Statut(version?.Statut),
                new TotauxEpn(t.Vote, t.Actuel, t.Execution, t.Demande, t.Projet, rp),
                complement?.Commentaire, complement?.PriseEnCompte,
                version?.Statut == StatutFiche.Validee ? ProjetFige(version.FicheJson) : null)));

            var justifications = db.CommentairesAlerte.AsNoTracking().Where(c => c.ExerciceId == exerciceId && c.EpnId == e.Id).ToList()
                .ToDictionary(c => (c.Code, c.Cle), c => c.Texte);
            anomalies.AddRange(new ServiceControles(db).ControlerFiche(exerciceId, e.Id)
                .Select(a => new AnomalieRecap(e.Code, a, justifications.GetValueOrDefault((a.Code, a.Cle)))));
        }

        var recap = ConstructeurRecap.Construire(lignes);
        var codes = recap.Sections.SelectMany(s => s.Lignes).ToDictionary(l => "EPN:" + l.CodeEpn, l => l.CodeEpn);
        anomalies.InsertRange(0, ConstructeurRecap.Controler(recap)
            .Select(a => new AnomalieRecap(codes.GetValueOrDefault(a.Cle, ""), a, null)));

        var libelleSection = sectionId is int sid && sections.TryGetValue(sid, out var s) ? $"Section {s.Code} · {s.Libelle}" : null;
        return new DonneesRecap(n1, sectionId is null && epns.Count == tous.Count && tous.Count > 0, libelleSection, recap,
            anomalies, db.Cadrages.AsNoTracking().SingleOrDefault(k => k.ExerciceId == exerciceId),
            db.Exercices.AsNoTracking().Where(x => x.Id == exerciceId).Select(x => x.Parametres).Single().MoisReference);
    }

    public void EnregistrerCadrage(int exerciceId, decimal transmis, decimal mesuresNouvelles, decimal transferts, decimal additionnelles, decimal sortiesCarriere)
    {
        Droits.ExigerAdministrateur(db);
        var k = db.Cadrages.SingleOrDefault(x => x.ExerciceId == exerciceId);
        if (k is null) db.Cadrages.Add(k = new Cadrage { ExerciceId = exerciceId });
        (k.CadrageTransmis, k.MesuresNouvelles, k.TransfertsSolde, k.MesuresAdditionnelles, k.SortiesCarriere)
            = (transmis, mesuresNouvelles, transferts, additionnelles, sortiesCarriere);
        db.SaveChanges();
    }

    public Cadrage? Cadrage(int exerciceId)
    {
        Droits.Exiger(db);
        return db.Cadrages.AsNoTracking().SingleOrDefault(k => k.ExerciceId == exerciceId);
    }

    public void JournaliserExport(int exerciceId, string fichier)
    {
        Droits.Exiger(db);
        new ServiceJournal(db).Ecrire(ActionJournal.Export, "Recapitulatif", exerciceId.ToString(), null, Path.GetFileName(fichier));
        db.SaveChanges();
    }

    public static string Statut(StatutFiche? statut) => statut switch
    {
        null => "Non validée",
        StatutFiche.Validee => "Validée",
        StatutFiche.Rouverte => "Rouverte",
        _ => "À revoir",
    };

    private static decimal ProjetFige(string ficheJson)
    {
        using var doc = JsonDocument.Parse(ficheJson);
        return doc.RootElement.EnumerateArray().Sum(l => l.GetProperty("Projet").GetDecimal());
    }
}
