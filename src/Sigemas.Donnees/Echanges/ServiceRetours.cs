using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Echanges;

/// <summary>Résumé d'un fichier de retour du chef d'équipe.</summary>
public sealed record ResumeRetour(int ExerciceN1, string Emetteur, string Destinataire, string? CourrielDestinataire, DateTime LeUtc,
    string Empreinte, int Decisions, int Epn);

internal sealed record ManifesteRetour(int Format, int ExerciceN1, string Emetteur, string Poste, string Destinataire, DateTime LeUtc, string Empreinte);

internal sealed record ContenuRetour(List<DecisionRetour> Decisions, CadrageRetour? Cadrage, List<EpnRetour> Epn);

internal sealed record DecisionRetour(string CodeEpn, StatutFiche Statut, int NumeroVersion, DateTime Le, string Par, string? Motif);

internal sealed record CadrageRetour(decimal Transmis, decimal MesuresNouvelles, decimal TransfertsSolde, decimal MesuresAdditionnelles, decimal SortiesCarriere);

internal sealed record EpnRetour(string Code, string Sigle, string Nom, TypeEpn Type, string CodeSection, string LibelleSection, string? CodeSigobe);

/// <summary>
/// Retour du chef d'équipe vers un chargé d'étude (fichier .sgr : manifeste + contenu JSON, empreinte SHA-256) :
/// décisions sur ses fiches, cadrage de l'exercice et EPN qui lui sont affectés.
/// </summary>
public sealed class ServiceRetours(SigemasContext db)
{
    public const int Format = 1;
    private const string EntreeContenu = "retour.json", EntreeManifeste = "manifeste.json";
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.General) { RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true };

    public static string NomFichier(string destinataire, int exerciceN1, DateTime le)
    {
        var qui = new string([.. destinataire.Select(c => char.IsLetterOrDigit(c) || c is '.' or '-' ? c : '-')]);
        return $"Retour_{qui}_{exerciceN1}_{le.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture)}.sgr";
    }

    /// <summary>Chef d'équipe : retour pour le chargé d'étude de son équipe qui a l'EPN choisi, sur tous ses EPN.</summary>
    public (byte[] Contenu, ResumeRetour Resume) Exporter(int exerciceId, string codeEpn)
    {
        Droits.ExigerChefEquipe(db);
        var session = Droits.Exiger(db);
        var n1 = db.Exercices.AsNoTracking().Where(x => x.Id == exerciceId).Select(x => x.ExerciceN1).Single();
        var membres = session.MembresEquipe.ToList();
        var charge = (from a in db.Affectations.AsNoTracking()
                      join u in db.Utilisateurs.AsNoTracking() on a.UtilisateurId equals u.Id
                      where a.CodeEpn == codeEpn && u.Profil == Profil.ChargeEtude && u.Actif && membres.Contains(u.Id)
                      orderby u.Identifiant
                      select u).FirstOrDefault()
            ?? throw new ErreurMetier($"Aucun chargé d'étude de votre équipe n'a l'EPN {codeEpn} : affectez-le dans « Comptes et affectations ».");

        var codes = db.Affectations.AsNoTracking().Where(a => a.UtilisateurId == charge.Id).Select(a => a.CodeEpn).ToList();
        var epns = db.Epns.AsNoTracking().Where(e => e.ExerciceId == exerciceId && codes.Contains(e.Code)).OrderBy(e => e.Code).ToList();
        var sections = db.Sections.AsNoTracking().ToDictionary(s => s.Id);
        var noms = db.Utilisateurs.AsNoTracking().ToDictionary(u => u.Id, u => u.Identifiant);
        var decisions = new List<DecisionRetour>();
        foreach (var e in epns)
        {
            var v = db.VersionsFiche.AsNoTracking().Where(x => x.ExerciceId == exerciceId && x.EpnId == e.Id).OrderByDescending(x => x.Numero).FirstOrDefault();
            if (v is not null)
                decisions.Add(new DecisionRetour(e.Code, v.Statut, v.Numero, v.ValideeLe, noms.GetValueOrDefault(v.ValideePar, "inconnu"), v.MotifReouverture));
        }
        var k = db.Cadrages.AsNoTracking().SingleOrDefault(x => x.ExerciceId == exerciceId);
        var contenu = new ContenuRetour(decisions,
            k is null ? null : new CadrageRetour(k.CadrageTransmis, k.MesuresNouvelles, k.TransfertsSolde, k.MesuresAdditionnelles, k.SortiesCarriere),
            [.. epns.Select(e => new EpnRetour(e.Code, e.Sigle, e.Nom, e.Type, sections[e.SectionId].Code, sections[e.SectionId].Libelle, e.CodeSigobe))]);

        var octets = JsonSerializer.SerializeToUtf8Bytes(contenu, Options);
        var manifeste = new ManifesteRetour(Format, n1, session.Identifiant, session.Poste, charge.Identifiant, db.Horloge.GetUtcNow().UtcDateTime,
            Convert.ToHexStringLower(SHA256.HashData(octets)));
        var flux = new MemoryStream();
        using (var zip = new ZipArchive(flux, ZipArchiveMode.Create, true))
        {
            using (var s = zip.CreateEntry(EntreeManifeste).Open()) JsonSerializer.Serialize(s, manifeste, Options);
            using (var s = zip.CreateEntry(EntreeContenu, CompressionLevel.Optimal).Open()) s.Write(octets);
        }
        new ServiceJournal(db).Ecrire(ActionJournal.Export, "Retour", $"{exerciceId}/{charge.Identifiant}", null,
            $"Retour pour {charge.Identifiant} : {decisions.Count} décision(s), {epns.Count} EPN, empreinte {manifeste.Empreinte}");
        return (flux.ToArray(), Resume(manifeste, contenu, charge.Courriel));
    }

    /// <summary>Chargé d'étude destinataire : enregistre les EPN affectés, les décisions du chef et le cadrage, en une transaction.</summary>
    public ResumeRetour Importer(byte[] fichier)
    {
        var session = Droits.Exiger(db);
        var (manifeste, contenu) = Ouvrir(fichier);
        if (!string.Equals(manifeste.Destinataire, session.Identifiant, StringComparison.OrdinalIgnoreCase))
            throw new ErreurMetier($"Ce retour est destiné à {manifeste.Destinataire} : connectez-vous avec ce compte pour l'intégrer.");
        var exercice = db.Exercices.AsNoTracking().SingleOrDefault(x => x.ExerciceN1 == manifeste.ExerciceN1)
            ?? throw new ErreurMetier($"L'exercice {manifeste.ExerciceN1} n'existe pas sur ce poste : ouvrez-le avant d'intégrer ce retour.");
        if (exercice.Statut == StatutExercice.Clos) throw new ErreurMetier($"L'exercice {manifeste.ExerciceN1} est clos : intégration impossible.");
        var c = exercice.Id;
        var maintenant = db.Horloge.GetUtcNow().UtcDateTime;

        using var transaction = db.Database.BeginTransaction();
        try
        {
            foreach (var e in contenu.Epn)
            {
                if (!db.Epns.Any(x => x.ExerciceId == c && x.Code == e.Code))
                {
                    var section = db.Sections.SingleOrDefault(s => s.Code == e.CodeSection)
                        ?? db.Sections.Add(new Section { Code = e.CodeSection, Libelle = e.LibelleSection }).Entity;
                    db.SaveChanges();
                    db.Epns.Add(new Epn { ExerciceId = c, Code = e.Code, Sigle = e.Sigle, Nom = e.Nom, Type = e.Type, SectionId = section.Id, CodeSigobe = e.CodeSigobe });
                }
                if (!db.Affectations.Any(a => a.UtilisateurId == session.UtilisateurId && a.CodeEpn == e.Code))
                    db.Affectations.Add(new Affectation { UtilisateurId = session.UtilisateurId, CodeEpn = e.Code });
                db.SaveChanges();
                session.AjouterEpn(e.Code);
            }
            foreach (var d in contenu.Decisions)
            {
                var decision = db.DecisionsChef.SingleOrDefault(x => x.ExerciceId == c && x.CodeEpn == d.CodeEpn);
                if (decision is null) db.DecisionsChef.Add(decision = new DecisionChef { ExerciceId = c, CodeEpn = d.CodeEpn, Par = d.Par });
                (decision.Statut, decision.NumeroVersion, decision.Le, decision.Par, decision.Motif, decision.RecueLe)
                    = (d.Statut, d.NumeroVersion, d.Le, d.Par, d.Motif, maintenant);
            }
            if (contenu.Cadrage is { } k)
            {
                var cadrage = db.Cadrages.SingleOrDefault(x => x.ExerciceId == c);
                if (cadrage is null) db.Cadrages.Add(cadrage = new Cadrage { ExerciceId = c });
                (cadrage.CadrageTransmis, cadrage.MesuresNouvelles, cadrage.TransfertsSolde, cadrage.MesuresAdditionnelles, cadrage.SortiesCarriere)
                    = (k.Transmis, k.MesuresNouvelles, k.TransfertsSolde, k.MesuresAdditionnelles, k.SortiesCarriere);
            }
            db.SaveChanges();
            new ServiceJournal(db).Ecrire(ActionJournal.Import, "Retour", manifeste.Empreinte[..16], null,
                $"Retour de {manifeste.Emetteur} ({manifeste.Poste}) du {manifeste.LeUtc:yyyy-MM-dd HH:mm} UTC : {contenu.Decisions.Count} décision(s), {contenu.Epn.Count} EPN, empreinte {manifeste.Empreinte}");
            transaction.Commit();
            if (db.Ancre is not null && JournalChaine.Dernier(db) is { } dernier) db.Ancre.Ecrire(dernier.Id, dernier.Empreinte);
        }
        catch
        {
            db.ChangeTracker.Clear();
            throw;
        }
        return Resume(manifeste, contenu, null);
    }

    private static ResumeRetour Resume(ManifesteRetour m, ContenuRetour c, string? courriel) =>
        new(m.ExerciceN1, m.Emetteur, m.Destinataire, courriel, m.LeUtc, m.Empreinte, c.Decisions.Count, c.Epn.Count);

    private static (ManifesteRetour, ContenuRetour) Ouvrir(byte[] fichier)
    {
        const string Illisible = "Ce fichier n'est pas un retour SIGEMAS lisible.";
        try
        {
            using var zip = new ZipArchive(new MemoryStream(fichier), ZipArchiveMode.Read);
            var manifeste = JsonSerializer.Deserialize<ManifesteRetour>(Lire(zip, EntreeManifeste), Options) ?? throw new ErreurMetier(Illisible);
            if (manifeste.Format != Format) throw new ErreurMetier($"Retour au format {manifeste.Format} : cette version de SIGEMAS lit le format {Format}.");
            var octets = Lire(zip, EntreeContenu);
            if (!string.Equals(Convert.ToHexStringLower(SHA256.HashData(octets)), manifeste.Empreinte, StringComparison.Ordinal))
                throw new ErreurMetier("Retour altéré ou incomplet : son empreinte SHA-256 ne correspond pas à son contenu. Demandez au chef d'équipe de le renvoyer.");
            var contenu = JsonSerializer.Deserialize<ContenuRetour>(octets, Options) ?? throw new ErreurMetier(Illisible);
            if (contenu.Epn.Any(e => string.IsNullOrWhiteSpace(e.Code) || e.Code.Length > 50 || string.IsNullOrWhiteSpace(e.CodeSection)))
                throw new ErreurMetier("Retour incohérent : code d'EPN ou de section invalide.");
            return (manifeste, contenu);
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException or IOException or NotSupportedException)
        {
            throw new ErreurMetier(Illisible);
        }
    }

    private static byte[] Lire(ZipArchive zip, string nom)
    {
        var entree = zip.GetEntry(nom) ?? throw new InvalidDataException(nom);
        if (entree.Length > 50L * 1024 * 1024) throw new ErreurMetier("Retour trop volumineux.");
        using var s = entree.Open();
        var flux = new MemoryStream();
        s.CopyTo(flux);
        return flux.ToArray();
    }
}
