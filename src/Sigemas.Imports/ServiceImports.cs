using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Donnees.Services;
using Sigemas.Noyau;

namespace Sigemas.Imports;

/// <summary>Données que l'utilisateur fait correspondre à une colonne du fichier.</summary>
public enum Donnee { Vote, Actuel, Execution, TransfertSolde, Avancement, PrimeExceptionnelle, SpecialiteMedicale, AutreAvantage, Recouvre, Demande }

public static class Correspondances
{
    public static IReadOnlyList<Donnee> Attendues(TypeImport type) => type switch
    {
        TypeImport.Budget => [Donnee.Vote, Donnee.Actuel, Donnee.Execution],
        TypeImport.Recettes => [Donnee.Recouvre],
        TypeImport.ProjetEpn => [Donnee.Demande],
        _ => [Donnee.TransfertSolde, Donnee.Avancement, Donnee.PrimeExceptionnelle, Donnee.SpecialiteMedicale, Donnee.AutreAvantage],
    };

    /// <summary>Colonnes des modèles d'ABDEL : fiche « OIPR_BP » (C, D, E) et « Données de la Solde » (C à G) ; 1, 2, 3… dans un PDF.</summary>
    public static IReadOnlyDictionary<Donnee, int> ParDefaut(TypeImport type, bool estPdf)
    {
        // Situation des recettes SIGOBE : « Recette PEC » (6e colonne), les recettes recouvrées.
        if (type == TypeImport.Recettes) return new Dictionary<Donnee, int> { [Donnee.Recouvre] = estPdf ? 6 : 3 };
        var attendues = Attendues(type);
        return attendues.Select((d, i) => (d, i)).ToDictionary(x => x.d, x => (estPdf ? 1 : 3) + x.i);
    }

    /// <summary>Correspondances proposées pour le fichier lu.</summary>
    /// <remarks>Situation d'exécution annexe SIGOBE : exécution = liquidations visées par le contrôle financier.</remarks>
    public static IReadOnlyDictionary<Donnee, int> ParDefaut(TypeImport type, TableauLu tableau)
    {
        if (type == TypeImport.Budget && tableau.Modele == ModeleFichier.SigobeAnnexe)
            return new Dictionary<Donnee, int> { [Donnee.Vote] = 1, [Donnee.Actuel] = 2, [Donnee.Execution] = 4 };
        // Projet de l'EPN : la colonne dont l'intitulé parle du projet, sinon la dernière colonne de montants.
        if (type == TypeImport.ProjetEpn && tableau.Lignes.SelectMany(l => l.Montants.Keys).Distinct().Order().ToList() is { Count: > 0 } avecMontants)
            return new Dictionary<Donnee, int>
            {
                [Donnee.Demande] = avecMontants.FirstOrDefault(c => tableau.Colonnes.TryGetValue(c, out var t) && t.Contains("projet", StringComparison.OrdinalIgnoreCase),
                    avecMontants[^1]),
            };
        return ParDefaut(type, tableau.EstPdf);
    }

    public static string Libelle(Donnee d) => d switch
    {
        Donnee.Vote => "Budget voté N",
        Donnee.Actuel => "Budget actuel N",
        Donnee.Execution => "Exécution",
        Donnee.TransfertSolde => "Transfert de solde",
        Donnee.Avancement => "Avancement indiciaire",
        Donnee.PrimeExceptionnelle => "Prime exceptionnelle",
        Donnee.SpecialiteMedicale => "Spécialité médicale",
        Donnee.Recouvre => "Recettes recouvrées",
        Donnee.Demande => "Projet de l'EPN (N+1)",
        _ => "Autre avantage communiqué par la Solde",
    };

    internal static TypeMouvement TypeMouvement(Donnee d) => d switch
    {
        Donnee.TransfertSolde => Noyau.TypeMouvement.TransfertSolde,
        Donnee.Avancement => Noyau.TypeMouvement.Avancement,
        Donnee.PrimeExceptionnelle => Noyau.TypeMouvement.PrimeExceptionnelle,
        Donnee.SpecialiteMedicale => Noyau.TypeMouvement.SpecialiteMedicale,
        Donnee.AutreAvantage => Noyau.TypeMouvement.AvantageHorsBulletin,
        _ => throw new ArgumentOutOfRangeException(nameof(d)),
    };
}

public sealed record LigneAnalysee(int Numero, string Code, Population Population, string Libelle, IReadOnlyDictionary<Donnee, decimal> Montants, string? Rejet);

/// <summary>Résultat de l'écran de vérification (CI-06) : rien n'est encore écrit.</summary>
public sealed record AnalyseImport(
    TypeImport Type, string NomFichier, string Empreinte, int LignesLues, IReadOnlyList<LigneAnalysee> Lignes,
    IReadOnlyDictionary<Donnee, decimal> TotauxFichier, IReadOnlyDictionary<Donnee, decimal> TotauxRetenus,
    string? DejaImporte, IReadOnlyList<string> Remarques, EnTeteFichier? EnTete = null)
{
    public int LignesRetenues => Lignes.Count(l => l.Rejet is null);
    public int LignesRejetees => Lignes.Count(l => l.Rejet is not null);
}

/// <summary>M6 : imports du budget et de l'exécution (SIGOBE) et des données de la Solde, avec vérification préalable.</summary>
public sealed class ServiceImports(SigemasContext db)
{
    public const int TailleMax = 20 * 1024 * 1024;
    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

    public AnalyseImport Analyser(int exerciceId, int epnId, TypeImport type, string nomFichier, byte[] contenu, string? onglet,
        IReadOnlyDictionary<Donnee, int> colonnes)
    {
        Droits.ExigerSaisie(db, epnId);
        if (contenu.Length > TailleMax) throw new ErreurMetier("Le fichier dépasse 20 Mo.");
        if (contenu.Length == 0) throw new ErreurMetier("Le fichier est vide.");
        var choisies = colonnes.Where(c => Correspondances.Attendues(type).Contains(c.Key)).ToDictionary();
        if (choisies.Count == 0) throw new ErreurMetier("Indiquez au moins une colonne à importer.");
        var tableau = LecteurTableaux.Lire(nomFichier, contenu, onglet, OngletsPreferes(type));
        var comptes = db.Comptes.AsNoTracking().Select(c => new { c.Code, c.Population }).AsEnumerable().Select(c => (c.Code, c.Population)).ToHashSet();

        var totauxFichier = choisies.Keys.ToDictionary(d => d, _ => 0m);
        var lignes = new List<LigneAnalysee>();
        var remarques = new List<string>();
        foreach (var groupe in tableau.Lignes.GroupBy(l => (l.Code, l.Population)))
        {
            var montants = choisies.ToDictionary(c => c.Key, c => groupe.Sum(l => l.Montants.GetValueOrDefault(c.Value)));
            foreach (var (d, m) in montants) totauxFichier[d] += m;
            if (groupe.Count() > 1) remarques.Add($"Le compte {groupe.Key.Code} ({groupe.Key.Population}) figure {groupe.Count()} fois : montants cumulés.");
            var premiere = groupe.First();
            var illisible = groupe.SelectMany(l => l.Illisibles).FirstOrDefault();
            string? rejet = type == TypeImport.Recettes
                    ? (premiere.Bloc?.Contains("ressources propres", StringComparison.OrdinalIgnoreCase) == true ? null : "Hors ressources propres")
                : !comptes.Contains(groupe.Key) ? "Compte inconnu de la nomenclature"
                : illisible is not null ? $"Montant illisible « {illisible} »"
                : type == TypeImport.Budget && montants.Values.Any(m => m < 0) ? "Montant négatif"
                : null;
            lignes.Add(new LigneAnalysee(premiere.Numero, premiere.Code, premiere.Population, premiere.Libelle, montants, rejet));
        }
        remarques.InsertRange(0, RemarquesEnTete(exerciceId, epnId, type, tableau, choisies.ContainsKey(Donnee.Execution)));
        if (tableau.OngletsAvecComptes > 1)
            remarques.Insert(0, $"Le classeur a {tableau.OngletsAvecComptes} onglets avec des comptes : vérifiez l'onglet choisi (« {tableau.Onglet} »).");
        var totauxRetenus = choisies.Keys.ToDictionary(d => d, d => lignes.Where(l => l.Rejet is null).Sum(l => l.Montants[d]));

        var empreinte = Convert.ToHexString(SHA256.HashData(contenu));
        var deja = db.FichiersImportes.AsNoTracking()
            .Where(f => f.ExerciceId == exerciceId && f.EpnId == epnId && f.Type == type && f.Empreinte == empreinte)
            .OrderByDescending(f => f.Le).Select(f => new { f.Le, f.Utilisateur }).FirstOrDefault();
        var dejaImporte = deja is null ? null
            : $"Ce fichier a déjà été importé le {deja.Le.ToLocalTime().ToString("dd/MM/yyyy 'à' HH:mm", Fr)} par {deja.Utilisateur}.";

        return new AnalyseImport(type, Path.GetFileName(nomFichier), empreinte, tableau.Lignes.Count, lignes.OrderBy(l => l.Numero).ToList(),
            totauxFichier, totauxRetenus, dejaImporte, remarques, tableau.EnTete);
    }

    /// <summary>Ce que l'en-tête d'un état SIGOBE contredit : autre EPN, autre exercice, date comptable autre que la fin du mois de référence, état des recettes.</summary>
    private IEnumerable<string> RemarquesEnTete(int exerciceId, int epnId, TypeImport type, TableauLu tableau, bool execution)
    {
        if (tableau.Modele == ModeleFichier.SigobeRecettes && type != TypeImport.Recettes)
            yield return "Ce fichier est la situation d'exécution des recettes : la fiche n'en reprend rien. Importez la situation d'exécution annexe (dépenses).";
        if (type == TypeImport.Recettes && AnneeRecettesRefusee(exerciceId, tableau.EnTete) is string refus) yield return refus;
        if (tableau.EnTete is not { } t || type == TypeImport.Solde) yield break;
        var epn = db.Epns.AsNoTracking().Where(e => e.Id == epnId).Select(e => new { e.Code, e.Nom, e.CodeSigobe }).Single();
        if (t.CodeEpn is not null && !string.Equals(t.CodeEpn, epn.Code, StringComparison.OrdinalIgnoreCase) && t.CodeEpn != epn.CodeSigobe)
            yield return $"Le fichier porte sur l'EPN {t.CodeEpn} ({t.NomEpn}) et non sur {epn.Code} : vérifiez l'EPN choisi.";
        var p = db.Exercices.AsNoTracking().Where(x => x.Id == exerciceId).Select(x => x.Parametres).Single();
        var n1 = p.ExerciceN1;
        if (type == TypeImport.Budget && t.Exercice is int annee && annee != n1 - 1)
            yield return $"Le fichier porte sur l'exercice {annee} ; l'exercice {n1} attend l'exécution {n1 - 1}.";
        if (type == TypeImport.Budget && execution && t.DateComptable is DateOnly d && d != p.FinMoisReference)
            yield return $"Exécution à la date comptable du {d:dd/MM/yyyy} : la fiche la présente comme l'exécution au {p.FinMoisReference:dd/MM/yyyy} (mois de référence {p.MoisReference}) et l'estimation au 31/12 la porte sur 12 mois.";
    }

    /// <summary>Les recettes servent à l'estimation de fin N (prime d'intéressement) et N-1 pour mémoire : toute autre année est refusée.</summary>
    private string? AnneeRecettesRefusee(int exerciceId, EnTeteFichier? t)
    {
        var n = db.Exercices.AsNoTracking().Where(x => x.Id == exerciceId).Select(x => x.ExerciceN1).Single() - 1;
        return t?.Exercice switch
        {
            null => "L'exercice de la situation des recettes est illisible : utilisez l'état SIGOBE « Situation d'exécution des recettes ».",
            int a when a == n || a == n - 1 => null,
            int a => $"Les recettes doivent porter sur {n} (estimation de fin d'exercice) ou {n - 1} ; ce fichier porte sur {a}.",
        };
    }

    /// <summary>CI-06 : rejoue l'analyse sur le contenu et refuse si elle diffère de celle affichée, puis écrit.</summary>
    public void Integrer(int exerciceId, int epnId, AnalyseImport vue, byte[] contenu, string? onglet, IReadOnlyDictionary<Donnee, int> colonnes)
    {
        var analyse = Analyser(exerciceId, epnId, vue.Type, vue.NomFichier, contenu, onglet, colonnes);
        if (analyse.Empreinte != vue.Empreinte || analyse.LignesRetenues != vue.LignesRetenues
            || !analyse.TotauxRetenus.OrderBy(t => t.Key).SequenceEqual(vue.TotauxRetenus.OrderBy(t => t.Key)))
            throw new ErreurMetier("Le fichier a changé depuis la vérification : relancez l'analyse.");
        if (analyse.LignesRetenues == 0) throw new ErreurMetier("Aucune ligne à intégrer : tous les comptes ont été rejetés.");
        if (analyse.Type == TypeImport.Recettes && AnneeRecettesRefusee(exerciceId, analyse.EnTete) is string refus) throw new ErreurMetier(refus);

        var session = Droits.Exiger(db);
        var code = db.Epns.AsNoTracking().Where(e => e.Id == epnId).Select(e => e.Code).Single();
        using var transaction = db.Database.BeginTransaction();
        var fichier = new FichierImporte
        {
            ExerciceId = exerciceId, EpnId = epnId, Type = analyse.Type, NomFichier = analyse.NomFichier, Empreinte = analyse.Empreinte,
            Contenu = contenu, Le = DateTime.UtcNow, Utilisateur = session.Identifiant, Lignes = analyse.LignesRetenues,
        };
        if (analyse.Type == TypeImport.Recettes)
            (fichier.Annee, fichier.DateComptable, fichier.Montant) = (analyse.EnTete!.Exercice, analyse.EnTete.DateComptable ?? new DateOnly(analyse.EnTete.Exercice!.Value, 12, 31),
                Franc(analyse.TotauxRetenus[Donnee.Recouvre]));
        db.FichiersImportes.Add(fichier);
        db.SaveChanges();

        var retenues = analyse.Lignes.Where(l => l.Rejet is null).ToList();
        if (analyse.Type is TypeImport.Budget or TypeImport.ProjetEpn) IntegrerBudget(exerciceId, epnId, retenues);
        else if (analyse.Type == TypeImport.Solde) IntegrerSolde(exerciceId, epnId, fichier, retenues);

        new ServiceJournal(db).Ecrire(ActionJournal.Import, nameof(FichierImporte), fichier.Id.ToString(CultureInfo.InvariantCulture), code,
            $"{analyse.Type switch { TypeImport.Budget => "Budget et exécution", TypeImport.Recettes => "Recettes recouvrées", TypeImport.ProjetEpn => "Projet de l'EPN", _ => "Données de la Solde" }} : {analyse.NomFichier}, {analyse.LignesRetenues} lignes, empreinte {analyse.Empreinte[..16]}");
        db.SaveChanges();
        transaction.Commit();
    }

    private void IntegrerBudget(int exerciceId, int epnId, IReadOnlyList<LigneAnalysee> lignes)
    {
        foreach (var l in lignes)
        {
            var ligne = db.LignesBudget.SingleOrDefault(b => b.ExerciceId == exerciceId && b.EpnId == epnId && b.Code == l.Code && b.Population == l.Population);
            if (ligne is null)
                db.LignesBudget.Add(ligne = new LigneBudgetSaisie { ExerciceId = exerciceId, EpnId = epnId, Code = l.Code, Population = l.Population });
            if (l.Montants.TryGetValue(Donnee.Vote, out var v)) ligne.Vote = Franc(v);
            if (l.Montants.TryGetValue(Donnee.Actuel, out var a)) ligne.Actuel = Franc(a);
            if (l.Montants.TryGetValue(Donnee.Execution, out var x)) ligne.Execution = Franc(x);
            if (l.Montants.TryGetValue(Donnee.Demande, out var d)) ligne.Demande = Franc(d);
        }
        db.SaveChanges();
    }

    private void IntegrerSolde(int exerciceId, int epnId, FichierImporte fichier, IReadOnlyList<LigneAnalysee> lignes)
    {
        var mouvements = new ServiceMouvements(db);
        var precedents = db.FichiersImportes.Where(f => f.ExerciceId == exerciceId && f.EpnId == epnId && f.Type == TypeImport.Solde && f.Id != fichier.Id)
            .Select(f => f.Id).ToList();
        foreach (var id in db.Mouvements.Where(m => m.FichierImporteId != null && precedents.Contains(m.FichierImporteId.Value) && m.Statut != StatutMouvement.Annule)
                     .Select(m => m.Id).ToList())
            mouvements.Annuler(id, $"Remplacé par l'import des données de la Solde « {fichier.NomFichier} ».");

        var n1 = db.Exercices.AsNoTracking().Where(x => x.Id == exerciceId).Select(x => x.ExerciceN1).Single();
        var extrait = new StringBuilder($"Import des données de la Solde : {fichier.NomFichier}\nEmpreinte SHA-256 : {fichier.Empreinte}\n\n");
        foreach (var l in lignes) extrait.AppendLine($"{l.Code};{l.Population};{l.Libelle};" + string.Join(";", l.Montants.Select(m => $"{Correspondances.Libelle(m.Key)}={m.Value.ToString(CultureInfo.InvariantCulture)}")));
        var piece = Encoding.UTF8.GetBytes(extrait.ToString());

        foreach (var l in lignes)
            foreach (var (donnee, montant) in l.Montants.Where(m => Franc(m.Value) != 0m))
            {
                // Un montant négatif communiqué par la Solde est une diminution : sortie du même montant.
                var m = new MontantForfaitaire(Correspondances.TypeMouvement(donnee), montant < 0 ? Sens.Sortie : Sens.Entree, new DateOnly(n1, 1, 1),
                    new CleCompte(l.Code, l.Population), Franc(Math.Abs(montant)), Periode.Encours);
                var saisi = mouvements.Ajouter(exerciceId, epnId, null, m);
                saisi.FichierImporteId = fichier.Id;
                db.SaveChanges();
                mouvements.JoindrePiece(saisi.Id, $"Solde_{Path.GetFileNameWithoutExtension(fichier.NomFichier)}.txt", piece);
                mouvements.Valider(saisi.Id);
            }
    }

    /// <summary>Remplace la grille de ce nom ; renvoie le nombre d'indices chargés.</summary>
    public int ImporterGrille(string nomGrille, string nomFichier, byte[] contenu, string? onglet)
    {
        Droits.Exiger(db);
        if (string.IsNullOrWhiteSpace(nomGrille)) throw new ErreurMetier("Donnez un nom à la grille.");
        if (contenu.Length > TailleMax) throw new ErreurMetier("Le fichier dépasse 20 Mo.");
        nomGrille = nomGrille.Trim();
        var indices = ImportGrille.Lire(contenu, onglet);
        using var transaction = db.Database.BeginTransaction();
        db.IndicesGrille.RemoveRange(db.IndicesGrille.Where(g => g.Grille == nomGrille));
        db.SaveChanges();
        db.IndicesGrille.AddRange(indices.Select(i => new IndiceGrille { Grille = nomGrille, Grade = i.Grade, Indice = i.Indice }));
        db.SaveChanges();
        new ServiceJournal(db).Ecrire(ActionJournal.Import, "Grille", nomGrille, null,
            $"{Path.GetFileName(nomFichier)} : {indices.Count} indices, empreinte {Convert.ToHexString(SHA256.HashData(contenu))[..16]}");
        db.SaveChanges();
        transaction.Commit();
        return indices.Count;
    }

    /// <summary>
    /// Reprend la liste des EPN du tableau récapitulatif dans l'exercice (chef d'équipe) : ajoute ceux qui manquent, garde ceux
    /// déjà saisis (même code). D'autres EPN restent ajoutables à la main. Renvoie (ajoutés, déjà présents).
    /// </summary>
    public (int Ajoutes, int Corriges, int Existants) ImporterListeEpn(int exerciceId, string nomFichier, byte[] contenu)
    {
        // Chef d'équipe, ou chargé d'étude sur son poste (ABDEL, 14/12) : les EPN repris ne lui sont pas affectés,
        // il prend ensuite en charge les siens ; il ne corrige que ceux qu'il a déjà en charge.
        var session = Droits.Exiger(db);
        if (contenu.Length > TailleMax) throw new ErreurMetier("Le fichier dépasse 20 Mo.");
        var liste = LecteurListeEpn.Lire(contenu);
        var referentiels = new ServiceReferentiels(db);
        using var transaction = db.Database.BeginTransaction();
        int ajoutes = 0, corriges = 0;
        foreach (var e in liste)
        {
            var existants = db.Epns.Where(x => x.ExerciceId == exerciceId).ToList();
            var sections = db.Sections.ToDictionary(x => x.Id);
            // Le référentiel fait foi : il retrouve l'EPN par son code SIGOBE, son code ou son sigle, et complète son nom, sa section
            // et son code SIGOBE ; le code de l'EPN ne change pas (ABDEL, 12/12).
            var epn = (e.CodeSigobe is null ? null : existants.FirstOrDefault(x => x.CodeSigobe == e.CodeSigobe))
                ?? existants.FirstOrDefault(x => string.Equals(x.Code, e.Code, StringComparison.OrdinalIgnoreCase));
            if (epn is null && e.Referentiel)
                epn = existants.FirstOrDefault(x => string.Equals(x.Sigle, e.Sigle, StringComparison.OrdinalIgnoreCase));
            if (epn is null)
            {
                referentiels.AjouterEpn(exerciceId, e.CodeSection, e.LibelleSection, e.Code, e.Sigle, e.Nom, TypeEpn.EPA, null, e.CodeSigobe, prendreEnCharge: false);
                ajoutes++;
            }
            else if (e.Referentiel && session.PeutSaisir(epn.Code) && (epn.Nom != e.Nom || epn.Sigle != e.Sigle || epn.CodeSigobe != e.CodeSigobe || sections[epn.SectionId].Code != e.CodeSection))
            {
                referentiels.ModifierEpn(epn.Id, e.CodeSection, e.LibelleSection.Length > 0 ? e.LibelleSection : sections[epn.SectionId].Libelle,
                    epn.Code, e.Sigle, e.Nom, epn.Type, epn.ChargeEtude, e.CodeSigobe);
                corriges++;
            }
        }
        new ServiceJournal(db).Ecrire(ActionJournal.Import, "ListeEpn", Path.GetFileName(nomFichier), null,
            $"{liste.Count} EPN lus, {ajoutes} ajoutés, {corriges} corrigés, empreinte {Convert.ToHexString(SHA256.HashData(contenu))[..16]}");
        db.SaveChanges();
        transaction.Commit();
        return (ajoutes, corriges, liste.Count - ajoutes - corriges);
    }

    /// <summary>Onglet proposé d'office : fiche « …_BP_… » pour le budget, « Données de la Solde » pour la Solde.</summary>
    public static IReadOnlyList<string> OngletsPreferes(TypeImport type)
        => type switch { TypeImport.Budget => ["_BP", "BP_", "FICHE", "BUDGET", "SIGOBE"], TypeImport.Recettes => ["RECETTE"], TypeImport.ProjetEpn => ["PROJET", "_BP", "BP_", "BUDGET"], _ => ["SOLDE"] };

    private static decimal Franc(decimal m) => Math.Round(m, 0, MidpointRounding.AwayFromZero);
}
