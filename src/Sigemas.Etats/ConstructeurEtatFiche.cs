using Sigemas.Noyau;
using Sigemas.Noyau.Controles;
using Sigemas.Noyau.Fiches;

namespace Sigemas.Etats;

/// <summary>Met la fiche calculée dans l'ordre et les groupes du modèle « OIPR_BP » de la DCB. Pur.</summary>
public static class ConstructeurEtatFiche
{
    public const string GroupeFiscal = "Charges fiscales et sociales";
    public const string GroupePermanent = "Salaires et accessoires du personnel permanent";
    public const string GroupeContractuel = "Salaires et accessoires du personnel sous contrat";

    /// <summary>Rubriques regroupées en « Charges fiscales et sociales », quelle que soit la population.</summary>
    public static readonly IReadOnlySet<string> RubriquesFiscales = new HashSet<string>
    {
        "Taxes et impôts directs", "Pensions de retraites des fonctionnaires et autres agents de l'Etat", "Cotisations sociales",
    };

    /// <summary>Comptes financés sur ressources propres de l'EPN.</summary>
    public static readonly IReadOnlyList<(string Code, string Libelle)> ComptesRessourcesPropres =
        [("665950", "Primes d'intéressement"), ("665960", "Indemnités de performance")];

    public static EtatFiche Construire(
        EnTete entete, FicheBudgetaire fiche, IReadOnlyList<ResultatMouvement> resultats,
        IReadOnlyList<ExecutionAnneeEtat> historique, string? evenements, string? commentaire,
        IReadOnlyList<Anomalie> anomalies, IReadOnlyDictionary<(string Code, string Cle), string> justifications,
        Identification identification)
    {
        var groupes = new[]
        {
            (Libelle: GroupeFiscal, Lignes: fiche.Lignes.Where(l => RubriquesFiscales.Contains(l.Compte.Rubrique)).ToList()),
            (Libelle: GroupePermanent, Lignes: fiche.Lignes.Where(l => !RubriquesFiscales.Contains(l.Compte.Rubrique) && l.Compte.Cle.Population == Population.Permanent).ToList()),
            (Libelle: GroupeContractuel, Lignes: fiche.Lignes.Where(l => !RubriquesFiscales.Contains(l.Compte.Rubrique) && l.Compte.Cle.Population == Population.Contractuel).ToList()),
        };

        var lignes = new List<LigneEtat>();
        foreach (var (libelle, membres) in groupes.Where(g => g.Lignes.Count > 0))
        {
            lignes.Add(Total(GenreLigne.Groupe, libelle, membres));
            foreach (var rubrique in membres.GroupBy(l => (l.Compte.Rubrique, l.Compte.Cle.Population)).OrderBy(g => g.Min(l => l.Compte.Ordre)))
            {
                foreach (var l in rubrique.OrderBy(l => l.Compte.Ordre))
                    lignes.Add(new LigneEtat(GenreLigne.Compte, l.Compte.Cle.Code, l.Compte.Libelle, l.Vote, l.Actuel, l.Execution,
                        l.Sorties, l.Entrees, l.Projection, l.Ajustement, l.Projet, l.Demande, l.Observation));
                lignes.Add(Total(GenreLigne.SousTotal, "Sous-total " + rubrique.Key.Rubrique, rubrique));
            }
        }
        lignes.Add(Total(GenreLigne.TotalGeneral, "Total général charges de personnel", fiche.Lignes));

        static IReadOnlyList<PosteSynthese> Postes(IEnumerable<(TypeMouvement Type, decimal Montant)> montants) => montants
            .GroupBy(m => m.Type).Select(g => (g.Key, Montant: g.Sum(m => m.Montant))).Where(g => g.Montant != 0m)
            .OrderBy(g => g.Key).Select(g => new PosteSynthese(LibellesMouvement.De(g.Key), g.Montant)).ToList();

        var entrees = resultats.Where(r => r.Mouvement.Sens == Sens.Entree).ToList();
        var sorties = resultats.Where(r => r.Mouvement.Sens == Sens.Sortie).ToList();

        return new EtatFiche(
            entete, lignes,
            Postes(entrees.Select(r => (r.Mouvement.Type, r.Encours.Total))),
            Postes(entrees.Select(r => (r.Mouvement.Type, r.Rappel.Total))),
            Postes(sorties.Where(r => r.Mouvement.Type == TypeMouvement.MesurePonctuelleN).Select(r => (r.Mouvement.Type, r.Total.Total))),
            Postes(sorties.Where(r => r.Mouvement.Type != TypeMouvement.MesurePonctuelleN).Select(r => (r.Mouvement.Type, r.Total.Total))),
            fiche.Lignes.Where(l => l.Ajustement > 0).Sum(l => l.Ajustement),
            fiche.Lignes.Where(l => l.Ajustement < 0).Sum(l => l.Ajustement),
            ComptesRessourcesPropres.Select(c => new PosteSynthese(c.Libelle, fiche.Lignes.Where(l => l.Compte.Cle.Code == c.Code).Sum(l => l.Projet))).ToList(),
            historique.OrderBy(h => h.Annee).ToList(), evenements, commentaire,
            anomalies.Select(a => new AnomalieEtat(a.Code, a.Niveau == NiveauControle.Bloquant ? "Bloquant" : "Alerte", a.Message,
                justifications.GetValueOrDefault((a.Code, a.Cle)))).ToList(),
            identification);
    }

    private static LigneEtat Total(GenreLigne genre, string libelle, IEnumerable<LigneFiche> lignes)
    {
        var t = TotalFiche.Sommer(libelle, lignes);
        return new LigneEtat(genre, "", libelle, t.Vote, t.Actuel, t.Execution, t.Sorties, t.Entrees, t.Projection, t.Ajustement, t.Projet, t.Demande, null);
    }
}
