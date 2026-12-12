using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Echanges;

/// <summary>
/// ADR-002 : chaque poste a sa base ; un paquet d'échange transporte toutes les données d'un EPN pour un exercice
/// (fichier .sgp : contenu JSON + manifeste avec l'empreinte SHA-256). Son import remplace les données de cet EPN sur le poste.
/// </summary>
public sealed class ServicePaquets(SigemasContext db)
{
    public const int Format = 1;
    public const long TailleMax = 300L * 1024 * 1024;
    private const string EntreeContenu = "paquet.json", EntreeManifeste = "manifeste.json";
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.General) { RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true };

    public static string NomFichier(string codeEpn, int exerciceN1, DateTime le)
    {
        var code = new string([.. codeEpn.Select(c => Path.GetInvalidFileNameChars().Contains(c) || c is '/' or '\\' or ':' ? '-' : c)]);
        return $"Paquet_{code}_{exerciceN1}_{le.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture)}.sgp";
    }

    public (byte[] Contenu, ResumePaquet Resume) Exporter(int exerciceId, int epnId)
    {
        Droits.ExigerSaisie(db, epnId);
        var session = Droits.Exiger(db);
        var n1 = db.Exercices.AsNoTracking().Where(x => x.Id == exerciceId).Select(x => x.ExerciceN1).Single();
        var e = db.Epns.AsNoTracking().Single(x => x.Id == epnId);
        var section = db.Sections.AsNoTracking().Single(s => s.Id == e.SectionId);
        var programme = e.ProgrammeId is int pid ? db.Programmes.AsNoTracking().SingleOrDefault(p => p.Id == pid) : null;
        var utilisateurs = db.Utilisateurs.AsNoTracking().ToDictionary(u => u.Id, u => u.Identifiant);
        string Qui(int id) => utilisateurs.GetValueOrDefault(id, "inconnu");

        var contenu = new ContenuPaquet(
            new EpnPaquet(e.Code, e.Sigle, e.Nom, e.Type, section.Code, section.Libelle, programme?.Code, programme?.Libelle, e.ChargeEtude, e.TauxInteressement),
            db.Agents.AsNoTracking().Where(a => a.EpnId == epnId).OrderBy(a => a.Id).AsEnumerable()
                .Select(a => new AgentPaquet(a.Id, a.Matricule, a.Nom, a.Emploi, a.Categorie, a.Indice, a.SoldeBase, a.Its, a.BrutImposable, a.Indemnites)).ToList(),
            db.FichiersImportes.AsNoTracking().Where(f => f.ExerciceId == exerciceId && f.EpnId == epnId && f.Type != TypeImport.Paquet).OrderBy(f => f.Id).AsEnumerable()
                .Select(f => new FichierPaquet(f.Id, f.Type, f.NomFichier, f.Empreinte, f.Contenu, f.Le, f.Utilisateur, f.Lignes, f.Annee, f.DateComptable, f.Montant)).ToList(),
            db.Mouvements.AsNoTracking().Include(m => m.Piece).Where(m => m.ExerciceId == exerciceId && m.EpnId == epnId).OrderBy(m => m.Id).AsEnumerable()
                .Select(m => new MouvementPaquet(m.AgentId, m.Type, m.Sens, m.Statut, m.DonneesJson, m.CreeLe, Qui(m.CreePar), m.MotifAnnulation,
                    m.FichierImporteId, m.Piece?.NomFichier, m.Piece?.Contenu)).ToList(),
            db.LignesBudget.AsNoTracking().Where(l => l.ExerciceId == exerciceId && l.EpnId == epnId).OrderBy(l => l.Id).AsEnumerable()
                .Select(l => new LigneBudgetPaquet(l.Code, l.Population, l.Vote, l.Actuel, l.Execution, l.Demande, l.Ajustement, l.Observation)).ToList(),
            db.ExecutionsAnterieures.AsNoTracking().Where(h => h.ExerciceId == exerciceId && h.EpnId == epnId).OrderBy(h => h.Annee).AsEnumerable()
                .Select(h => new HistoriquePaquet(h.Annee, h.BudgetFinal, h.Execution)).ToList(),
            db.ComplementsFiche.AsNoTracking().Where(k => k.ExerciceId == exerciceId && k.EpnId == epnId).AsEnumerable()
                .Select(k => new ComplementPaquet(k.Evenements, k.Commentaire, k.PriseEnCompte)).SingleOrDefault(),
            db.CommentairesAlerte.AsNoTracking().Where(k => k.ExerciceId == exerciceId && k.EpnId == epnId).OrderBy(k => k.Id).AsEnumerable()
                .Select(k => new CommentairePaquet(k.Code, k.Cle, k.Texte, Qui(k.Auteur), k.Le)).ToList(),
            db.VersionsFiche.AsNoTracking().Where(v => v.ExerciceId == exerciceId && v.EpnId == epnId).OrderBy(v => v.Numero).AsEnumerable()
                .Select(v => new VersionPaquet(v.Numero, v.Statut, Qui(v.ValideePar), v.ValideeLe, v.ParametresJson, v.FicheJson, v.MotifReouverture)).ToList(),
            db.Journal.AsNoTracking().Where(j => j.CodeEpn == e.Code).OrderBy(j => j.Id).AsEnumerable()
                .Select(j => new JournalPaquet(j.HorodatageUtc, j.Utilisateur, j.Poste, j.Action, j.TypeObjet, j.IdObjet, j.AncienneValeur, j.NouvelleValeur, j.Empreinte)).ToList());

        var octets = JsonSerializer.SerializeToUtf8Bytes(contenu, Options);
        var manifeste = new Manifeste(Format, n1, e.Code, e.Sigle, session.Identifiant, session.Poste, db.Horloge.GetUtcNow().UtcDateTime,
            Convert.ToHexStringLower(SHA256.HashData(octets)), contenu.Agents.Count, contenu.Mouvements.Count);

        var flux = new MemoryStream();
        using (var zip = new ZipArchive(flux, ZipArchiveMode.Create, true))
        {
            using (var s = zip.CreateEntry(EntreeManifeste).Open()) JsonSerializer.Serialize(s, manifeste, Options);
            using (var s = zip.CreateEntry(EntreeContenu, CompressionLevel.Optimal).Open()) s.Write(octets);
        }
        new ServiceJournal(db).Ecrire(ActionJournal.Export, "Paquet", $"{exerciceId}/{epnId}", e.Code, $"Empreinte {manifeste.Empreinte}");
        return (flux.ToArray(), Resume(manifeste, contenu));
    }

    /// <summary>Ouvre le paquet et vérifie son empreinte, sans rien écrire.</summary>
    public ResumePaquet Lire(byte[] paquet)
    {
        Droits.Exiger(db);
        var (manifeste, contenu) = Ouvrir(paquet);
        var derniere = db.Journal.AsNoTracking().Where(j => j.CodeEpn == manifeste.CodeEpn && j.Action != ActionJournal.Export && j.Action != ActionJournal.Connexion)
            .OrderByDescending(j => j.Id).Select(j => (DateTime?)j.HorodatageUtc).FirstOrDefault();
        return Resume(manifeste, contenu) with { DerniereModificationLocale = derniere };
    }

    /// <summary>Remplace sur ce poste toutes les données de l'EPN par celles du paquet, en une seule transaction.</summary>
    public ResumePaquet Importer(byte[] paquet)
    {
        var session = Droits.Exiger(db);
        var (manifeste, contenu) = Ouvrir(paquet);
        var exercice = db.Exercices.AsNoTracking().SingleOrDefault(x => x.ExerciceN1 == manifeste.ExerciceN1)
            ?? throw new ErreurMetier($"L'exercice {manifeste.ExerciceN1} n'existe pas sur ce poste : ouvrez-le avant d'importer ce paquet.");
        if (exercice.Statut == StatutExercice.Clos) throw new ErreurMetier($"L'exercice {manifeste.ExerciceN1} est clos : import impossible.");
        if (!session.PeutSaisir(contenu.Epn.Code)) throw new AccesRefuse($"L'EPN {contenu.Epn.Code} ne vous est pas affecté.");
        var c = exercice.Id;
        Verifier(contenu);

        var existant = db.Epns.SingleOrDefault(x => x.ExerciceId == c && x.Code == contenu.Epn.Code);
        if (existant is not null && db.VersionsFiche.AsNoTracking().Where(v => v.ExerciceId == c && v.EpnId == existant.Id)
                .OrderByDescending(v => v.Numero).Select(v => (StatutFiche?)v.Statut).FirstOrDefault() == StatutFiche.Validee)
            throw new ErreurMetier($"La fiche de {contenu.Epn.Code} est validée sur ce poste : rouvrez-la avant d'importer un paquet.");

        // Consolidation sur le poste du chef d'équipe : il crée l'EPN d'un membre de son équipe à la réception du paquet.
        var peutCreer = session.PeutAdministrer || session.PeutValider(contenu.Epn.Code);
        if (existant is null && !peutCreer)
            throw new ErreurMetier($"L'EPN {contenu.Epn.Code} n'existe pas sur ce poste pour l'exercice {manifeste.ExerciceN1} : seul l'administrateur ou le chef d'équipe peut le créer par un paquet.");
        var validationReconnue = session.PeutValider(contenu.Epn.Code);

        using var transaction = db.Database.BeginTransaction();
        try
        {
            var epn = session.PeutAdministrer || existant is null ? Epn(c, contenu.Epn, existant) : existant;
            Vider(c, epn.Id);

            var agents = contenu.Agents.ToDictionary(a => a.Id, a => new Agent
            {
                ExerciceId = c, EpnId = epn.Id, Matricule = a.Matricule, Nom = a.Nom, Emploi = a.Emploi, Categorie = a.Categorie, Indice = a.Indice,
                SoldeBase = a.SoldeBase, Its = a.Its, BrutImposable = a.BrutImposable, Indemnites = a.Indemnites,
            });
            var fichiers = contenu.Fichiers.ToDictionary(f => f.Id, f => new FichierImporte
            {
                ExerciceId = c, EpnId = epn.Id, Type = f.Type, NomFichier = f.NomFichier, Empreinte = f.Empreinte, Contenu = f.Contenu,
                Le = f.Le, Utilisateur = f.Utilisateur, Lignes = f.Lignes, Annee = f.Annee, DateComptable = f.DateComptable, Montant = f.Montant,
            });
            db.Agents.AddRange(agents.Values);
            db.FichiersImportes.AddRange(fichiers.Values);
            db.SaveChanges();

            var comptes = new Dictionary<string, int>();
            int Utilisateur(string identifiant) => comptes.TryGetValue(identifiant, out var id) ? id : comptes[identifiant] = CompteLocal(identifiant);

            foreach (var m in contenu.Mouvements)
            {
                var mouvement = new MouvementSaisi
                {
                    ExerciceId = c, EpnId = epn.Id, AgentId = m.AgentId is int a ? agents[a].Id : null, Type = m.Type, Sens = m.Sens, Statut = m.Statut,
                    DonneesJson = m.DonneesJson, CreeLe = m.CreeLe, CreePar = Utilisateur(m.CreePar), MotifAnnulation = m.MotifAnnulation,
                    FichierImporteId = m.FichierImporteId is int f ? fichiers[f].Id : null,
                };
                if (m.NomPiece is not null && m.ContenuPiece is not null)
                    mouvement.Piece = new PieceJustificative { ExerciceId = c, NomFichier = m.NomPiece, Contenu = m.ContenuPiece };
                db.Mouvements.Add(mouvement);
            }
            db.LignesBudget.AddRange(contenu.Budget.Select(l => new LigneBudgetSaisie
            {
                ExerciceId = c, EpnId = epn.Id, Code = l.Code, Population = l.Population, Vote = l.Vote, Actuel = l.Actuel, Execution = l.Execution,
                Demande = l.Demande, Ajustement = l.Ajustement, Observation = l.Observation,
            }));
            db.ExecutionsAnterieures.AddRange(contenu.Historique.Select(h => new ExecutionAnterieure
                { ExerciceId = c, EpnId = epn.Id, Annee = h.Annee, BudgetFinal = h.BudgetFinal, Execution = h.Execution }));
            if (contenu.Complement is { } k)
                db.ComplementsFiche.Add(new ComplementFiche { ExerciceId = c, EpnId = epn.Id, Evenements = k.Evenements, Commentaire = k.Commentaire, PriseEnCompte = k.PriseEnCompte });
            db.CommentairesAlerte.AddRange(contenu.Commentaires.Select(x => new CommentaireAlerte
                { ExerciceId = c, EpnId = epn.Id, Code = x.Code, Cle = x.Cle, Texte = x.Texte, Auteur = Utilisateur(x.Auteur), Le = x.Le }));
            db.VersionsFiche.AddRange(contenu.Versions.Select(v => new VersionFiche
            {
                ExerciceId = c, EpnId = epn.Id, Numero = v.Numero, ValideePar = Utilisateur(v.ValideePar), ValideeLe = v.ValideeLe,
                ParametresJson = v.ParametresJson, FicheJson = v.FicheJson,
                // Une validation n'est reprise telle quelle que par quelqu'un qui pourrait la donner lui-même (PeutValider).
                Statut = v.Statut == StatutFiche.Validee && !validationReconnue ? StatutFiche.ARevoir : v.Statut,
                MotifReouverture = v.Statut == StatutFiche.Validee && !validationReconnue
                    ? $"Version validée par {v.ValideePar} selon le paquet : à revalider sur ce poste." : v.MotifReouverture,
            }));
            var archive = new FichierImporte
            {
                ExerciceId = c, EpnId = epn.Id, Type = TypeImport.Paquet, NomFichier = NomFichier(manifeste.CodeEpn, manifeste.ExerciceN1, manifeste.LeUtc),
                Empreinte = manifeste.Empreinte, Contenu = paquet, Le = db.Horloge.GetUtcNow().UtcDateTime, Utilisateur = session.Identifiant,
                Lignes = contenu.Mouvements.Count,
            };
            db.FichiersImportes.Add(archive);
            db.SaveChanges();

            new ServiceJournal(db).Ecrire(ActionJournal.Import, "Paquet", archive.Id.ToString(CultureInfo.InvariantCulture), epn.Code,
                $"Paquet de {manifeste.Emetteur} ({manifeste.Poste}) du {manifeste.LeUtc:yyyy-MM-dd HH:mm} UTC, empreinte {manifeste.Empreinte}");
            transaction.Commit();
            if (db.Ancre is not null && JournalChaine.Dernier(db) is { } dernier) db.Ancre.Ecrire(dernier.Id, dernier.Empreinte);
        }
        catch (DbUpdateException ex)
        {
            db.ChangeTracker.Clear();
            throw new ErreurMetier("Paquet incohérent : ses données ne peuvent pas être enregistrées sur ce poste (" + (ex.InnerException?.Message ?? ex.Message) + ").");
        }
        catch
        {
            db.ChangeTracker.Clear();
            throw;
        }
        return Resume(manifeste, contenu);
    }

    private Epn Epn(int exerciceId, EpnPaquet p, Epn? epn)
    {
        var section = db.Sections.SingleOrDefault(s => s.Code == p.CodeSection)
            ?? db.Sections.Add(new Section { Code = p.CodeSection, Libelle = p.LibelleSection }).Entity;
        db.SaveChanges();
        int? programmeId = null;
        if (p.CodeProgramme is not null)
        {
            var programme = db.Programmes.SingleOrDefault(x => x.SectionId == section.Id && x.Code == p.CodeProgramme)
                ?? db.Programmes.Add(new Programme { SectionId = section.Id, Code = p.CodeProgramme, Libelle = p.LibelleProgramme ?? p.CodeProgramme }).Entity;
            db.SaveChanges();
            programmeId = programme.Id;
        }
        epn ??= db.Epns.Add(new Epn { ExerciceId = exerciceId, Code = p.Code, Sigle = p.Sigle, Nom = p.Nom }).Entity;
        (epn.Sigle, epn.Nom, epn.Type, epn.SectionId, epn.ProgrammeId, epn.ChargeEtude, epn.TauxInteressement) = (p.Sigle, p.Nom, p.Type, section.Id, programmeId, p.ChargeEtude, p.TauxInteressement);
        db.SaveChanges();
        return epn;
    }

    /// <summary>Retire les données locales de l'EPN (chaque retrait est journalisé) ; les paquets déjà importés restent archivés.</summary>
    private void Vider(int c, int epnId)
    {
        db.CommentairesAlerte.RemoveRange(db.CommentairesAlerte.Where(x => x.ExerciceId == c && x.EpnId == epnId));
        db.VersionsFiche.RemoveRange(db.VersionsFiche.Where(x => x.ExerciceId == c && x.EpnId == epnId));
        db.ComplementsFiche.RemoveRange(db.ComplementsFiche.Where(x => x.ExerciceId == c && x.EpnId == epnId));
        db.ExecutionsAnterieures.RemoveRange(db.ExecutionsAnterieures.Where(x => x.ExerciceId == c && x.EpnId == epnId));
        db.LignesBudget.RemoveRange(db.LignesBudget.Where(x => x.ExerciceId == c && x.EpnId == epnId));
        db.Mouvements.RemoveRange(db.Mouvements.Include(m => m.Piece).Where(x => x.ExerciceId == c && x.EpnId == epnId));
        db.SaveChanges();
        db.FichiersImportes.RemoveRange(db.FichiersImportes.Where(x => x.ExerciceId == c && x.EpnId == epnId && x.Type != TypeImport.Paquet));
        db.Agents.RemoveRange(db.Agents.Where(x => x.EpnId == epnId));
        db.SaveChanges();
    }

    /// <summary>Compte local de même identifiant ; s'il n'existe pas, un compte désactivé est créé pour garder l'auteur.</summary>
    private int CompteLocal(string identifiant)
    {
        identifiant = identifiant.Trim().ToLowerInvariant();
        var id = db.Utilisateurs.Where(u => u.Identifiant == identifiant).Select(u => (int?)u.Id).SingleOrDefault();
        if (id is int existant) return existant;
        var u = new Utilisateur
        {
            Identifiant = identifiant, NomComplet = $"{identifiant} (compte d'un autre poste)", Profil = Profil.ChargeEtude, Actif = false,
            HacheMotDePasse = MotDePasse.Hacher(Convert.ToHexString(RandomNumberGenerator.GetBytes(32))), CreeLe = db.Horloge.GetUtcNow().UtcDateTime,
        };
        db.Utilisateurs.Add(u);
        db.SaveChanges();
        return u.Id;
    }

    private static (Manifeste Manifeste, ContenuPaquet Contenu) Ouvrir(byte[] paquet)
    {
        const string Illisible = "Ce fichier n'est pas un paquet d'échange SIGEMAS lisible.";
        try
        {
            using var zip = new ZipArchive(new MemoryStream(paquet), ZipArchiveMode.Read);
            var manifeste = JsonSerializer.Deserialize<Manifeste>(Lire(zip, EntreeManifeste), Options) ?? throw new ErreurMetier(Illisible);
            if (manifeste.Format != Format) throw new ErreurMetier($"Paquet au format {manifeste.Format} : cette version de SIGEMAS lit le format {Format}.");
            var octets = Lire(zip, EntreeContenu);
            if (!string.Equals(Convert.ToHexStringLower(SHA256.HashData(octets)), manifeste.Empreinte, StringComparison.Ordinal))
                throw new ErreurMetier("Paquet altéré ou incomplet : son empreinte SHA-256 ne correspond pas à son contenu. Demandez à l'émetteur de le renvoyer.");
            ContenuPaquet contenu;
            try { contenu = JsonSerializer.Deserialize<ContenuPaquet>(octets, Options) ?? throw new JsonException(); }
            catch (JsonException) { throw new ErreurMetier("Paquet incohérent : contenu illisible ou incomplet."); }
            if (contenu.Epn.Code != manifeste.CodeEpn) throw new ErreurMetier(Illisible);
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
        if (entree.Length > TailleMax) throw new ErreurMetier("Paquet trop volumineux.");
        using var s = entree.Open();
        var flux = new MemoryStream();
        s.CopyTo(flux);
        return flux.ToArray();
    }

    private static ResumePaquet Resume(Manifeste m, ContenuPaquet contenu) =>
        new(m.CodeEpn, m.Sigle, m.ExerciceN1, m.Emetteur, m.Poste, m.LeUtc, m.Empreinte, contenu.Agents.Count, contenu.Mouvements.Count);

    /// <summary>
    /// L'empreinte prouve que le paquet est intact, pas qui l'a écrit : tout ce qui pourrait casser la base ou la fiche
    /// est vérifié avant d'écrire quoi que ce soit.
    /// </summary>
    private void Verifier(ContenuPaquet p)
    {
        static ErreurMetier Incoherent(string raison) => new("Paquet incohérent : " + raison);
        if (string.IsNullOrWhiteSpace(p.Epn.Code) || p.Epn.Code.Length > 50) throw Incoherent("code d'EPN invalide.");
        var agents = new HashSet<int>();
        var matricules = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var a in p.Agents)
        {
            if (!agents.Add(a.Id)) throw Incoherent($"agent {a.Id} en double.");
            if (string.IsNullOrWhiteSpace(a.Matricule) || !matricules.Add(a.Matricule.Trim())) throw Incoherent($"matricule « {a.Matricule} » vide ou en double.");
        }
        var fichiers = p.Fichiers.Select(f => f.Id).ToList();
        if (fichiers.Distinct().Count() != fichiers.Count) throw Incoherent("fichier importé en double.");
        foreach (var m in p.Mouvements)
        {
            if (m.AgentId is int a && !agents.Contains(a)) throw Incoherent($"un mouvement désigne l'agent {a}, absent du paquet.");
            if (m.FichierImporteId is int f && !fichiers.Contains(f)) throw Incoherent($"un mouvement désigne le fichier {f}, absent du paquet.");
            try { _ = MouvementSaisi.VersNoyauDepuis(m.DonneesJson) ?? throw new JsonException(); }
            catch (Exception ex) when (ex is JsonException or NotSupportedException) { throw Incoherent("détail d'un mouvement illisible."); }
        }
        var comptes = db.Comptes.AsNoTracking().Select(x => new { x.Code, x.Population }).AsEnumerable().Select(x => (x.Code, x.Population)).ToHashSet();
        foreach (var l in p.Budget)
            if (!comptes.Contains((l.Code, l.Population))) throw Incoherent($"compte {l.Code} ({l.Population}) inconnu de la nomenclature de ce poste.");
        if (p.Budget.Select(l => (l.Code, l.Population)).Distinct().Count() != p.Budget.Count) throw Incoherent("ligne de budget en double.");
        if (p.Historique.Select(h => h.Annee).Distinct().Count() != p.Historique.Count) throw Incoherent("année d'historique en double.");
        if (p.Commentaires.Select(k => (k.Code, k.Cle)).Distinct().Count() != p.Commentaires.Count) throw Incoherent("commentaire d'alerte en double.");
        if (p.Versions.Select(v => v.Numero).Distinct().Count() != p.Versions.Count) throw Incoherent("numéro de version de fiche en double.");
        foreach (var v in p.Versions)
        {
            try
            {
                _ = JsonSerializer.Deserialize<ParametresExercice>(v.ParametresJson, SigemasContext.OptionsJson);
                using var fiche = JsonDocument.Parse(v.FicheJson);
                if (fiche.RootElement.ValueKind != JsonValueKind.Array
                    || fiche.RootElement.EnumerateArray().Any(l => l.ValueKind != JsonValueKind.Object || !l.TryGetProperty("Projet", out var x) || !x.TryGetDecimal(out _)))
                    throw new JsonException();
            }
            catch (JsonException) { throw Incoherent($"version {v.Numero} de la fiche illisible."); }
        }
    }
}
