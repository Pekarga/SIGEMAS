using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees.Entites;
using Sigemas.Donnees.Securite;
using Sigemas.Noyau;
using Sigemas.Noyau.Fiches;

namespace Sigemas.Donnees.Services;

/// <summary>Ressources propres recouvrées d'une année, d'après le dernier import de la situation des recettes.</summary>
public sealed record RecettesAnnee(int Annee, DateOnly DateComptable, decimal Recouvre);

/// <param name="ProjetActuel">Projet actuel du compte 665950 (toutes populations), avant report de la prime.</param>
public sealed record EstimationInteressement(int ExerciceN, decimal? Taux, RecettesAnnee? NMoins1, RecettesAnnee? N, decimal? EstimationFinN, decimal? Prime,
    decimal ProjetActuel);

/// <summary>
/// Prime d'intéressement (compte 665950) estimée sur les ressources propres recouvrées : situation des recettes de N extrapolée au 31/12/N,
/// multipliée par le taux propre à l'EPN ; N-1 sert de référence. Le report dans la fiche passe par un mouvement validé, justifié par le calcul.
/// </summary>
public sealed class ServiceInteressement(SigemasContext db)
{
    public const string Compte = "665950";

    public EstimationInteressement Estimer(int exerciceId, int epnId)
    {
        Droits.ExigerSaisie(db, epnId);
        var exercice = db.Exercices.AsNoTracking().Single(x => x.Id == exerciceId);
        var n = exercice.ExerciceN1 - 1;
        var recettes = db.FichiersImportes.AsNoTracking()
            .Where(f => f.ExerciceId == exerciceId && f.EpnId == epnId && f.Type == TypeImport.Recettes && f.Annee != null && f.Montant != null)
            .Select(f => new { f.Id, f.Annee, f.DateComptable, f.Montant }).AsEnumerable()
            .GroupBy(f => f.Annee!.Value).ToDictionary(g => g.Key, g => g.MaxBy(f => f.Id)!);
        RecettesAnnee? Annee(int a) => recettes.TryGetValue(a, out var f)
            ? new RecettesAnnee(a, f.DateComptable ?? new DateOnly(a, 12, 31), f.Montant!.Value) : null;
        var recN = Annee(n);
        var estimation = recN is null ? (decimal?)null : PrimeInteressement.EstimerFinExercice(recN.DateComptable, recN.Recouvre);
        var taux = db.Epns.AsNoTracking().Where(x => x.Id == epnId).Select(x => x.TauxInteressement).Single();
        var projet = ProjetDuCompte(exerciceId, epnId);
        return new EstimationInteressement(n, taux, Annee(n - 1), recN, estimation,
            estimation is decimal e && taux is decimal t ? PrimeInteressement.Prime(e, t) : null, projet);
    }

    /// <summary>Le chargé d'étude indique le taux de l'EPN (fraction, 0,15 pour 15 %) ou null si l'EPN n'a pas droit à la prime.</summary>
    public void DefinirTaux(int exerciceId, int epnId, decimal? taux)
    {
        Droits.ExigerSaisie(db, epnId);
        if (taux is < 0m or > 1m) throw new ErreurMetier("Le taux d'intéressement doit être compris entre 0 et 100 %.");
        var epn = db.Epns.Single(x => x.Id == epnId && x.ExerciceId == exerciceId);
        epn.TauxInteressement = taux;
        db.SaveChanges();
    }

    /// <summary>Porte le projet du compte 665950 au montant de la prime estimée ; remplace un report précédent.</summary>
    public decimal Reporter(int exerciceId, int epnId)
    {
        var estimation = Estimer(exerciceId, epnId);
        if (estimation.N is null)
            throw new ErreurMetier($"Importez d'abord la situation des recettes {estimation.ExerciceN} pour estimer la prime d'intéressement.");
        if (estimation.Taux is null)
            throw new ErreurMetier("L'EPN n'a pas de taux de prime d'intéressement : le chargé d'étude l'indique si l'EPN y a droit.");
        if (estimation.Prime is not decimal prime || estimation.N is not { } recN)
            throw new ErreurMetier($"Importez d'abord la situation des recettes {estimation.ExerciceN} pour estimer la prime d'intéressement.");
        var n1 = estimation.ExerciceN + 1;
        var fichierN = db.FichiersImportes.AsNoTracking()
            .Where(f => f.ExerciceId == exerciceId && f.EpnId == epnId && f.Type == TypeImport.Recettes && f.Annee == recN.Annee)
            .OrderByDescending(f => f.Id).Select(f => new { f.Id, f.NomFichier, f.Empreinte }).First();
        var fichiersRecettes = db.FichiersImportes.Where(f => f.ExerciceId == exerciceId && f.EpnId == epnId && f.Type == TypeImport.Recettes)
            .Select(f => f.Id).ToList();
        var mouvements = new ServiceMouvements(db);
        using var transaction = db.Database.BeginTransaction();
        foreach (var id in db.Mouvements.Where(m => m.EpnId == epnId && m.FichierImporteId != null && fichiersRecettes.Contains(m.FichierImporteId.Value)
                     && m.Statut != StatutMouvement.Annule).Select(m => m.Id).ToList())
            mouvements.Annuler(id, "Remplacé par une nouvelle estimation de la prime d'intéressement.");
        var ecart = prime - ProjetDuCompte(exerciceId, epnId);
        if (ecart != 0m)
        {
            var m = new MontantForfaitaire(TypeMouvement.PrimeIndemnite, ecart > 0 ? Sens.Entree : Sens.Sortie, new DateOnly(n1, 1, 1),
                CleCompte.Permanent(Compte), Math.Abs(ecart), Periode.Encours);
            var saisi = mouvements.Ajouter(exerciceId, epnId, null, m);
            saisi.FichierImporteId = fichierN.Id;
            db.SaveChanges();
            var fr = CultureInfo.GetCultureInfo("fr-FR");
            var piece = new StringBuilder()
                .AppendLine($"Prime d'intéressement {n1} : {estimation.Taux * 100:0.##} % des ressources propres recouvrées estimées au 31/12/{recN.Annee}")
                .AppendLine($"Situation des recettes : {fichierN.NomFichier} (empreinte SHA-256 {fichierN.Empreinte})")
                .AppendLine(string.Create(fr, $"Recouvré au {recN.DateComptable:dd/MM/yyyy} : {recN.Recouvre:N0}"))
                .AppendLine(string.Create(fr, $"Estimation au 31/12/{recN.Annee} : {estimation.EstimationFinN:N0}"))
                .AppendLine(estimation.NMoins1 is { } r1 ? string.Create(fr, $"Pour mémoire, recouvré {r1.Annee} : {r1.Recouvre:N0}") : "Recettes N-1 non importées")
                .AppendLine(string.Create(fr, $"Prime estimée : {prime:N0} ; projet avant report : {prime - ecart:N0} ; écart porté au compte {Compte} : {ecart:N0}"))
                .ToString();
            mouvements.JoindrePiece(saisi.Id, $"Interessement_{n1}.txt", Encoding.UTF8.GetBytes(piece));
            mouvements.Valider(saisi.Id);
        }
        transaction.Commit();
        return ecart;
    }

    private decimal ProjetDuCompte(int exerciceId, int epnId)
        => new ServiceFiche(db).Calculer(exerciceId, epnId).Fiche.Lignes.Where(l => l.Compte.Cle.Code == Compte).Sum(l => l.Projet);
}
