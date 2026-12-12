using Sigemas.Noyau;

namespace Sigemas.Etats;

/// <summary>Agent (ou mesure sans agent) et coût calculé d'un mouvement validé.</summary>
public sealed record MouvementCourrier(string? Nom, string? Matricule, ResultatMouvement Resultat);

/// <summary>Ligne nominative d'un tableau du courrier : coût N+1 (rappel et encours) réparti comme dans le modèle de la DCB.</summary>
public sealed record LigneCourrier(string Nom, string Matricule, decimal Remuneration, decimal RetraitePatronale, decimal RetraiteSalariale,
    decimal ImpotPatronal, decimal ImpotSalarial)
{
    public decimal Total => Remuneration + RetraitePatronale + RetraiteSalariale + ImpotPatronal + ImpotSalarial;
}

public sealed record MesureCourrier(string Titre, IReadOnlyList<LigneCourrier> Lignes)
{
    public decimal Total => Lignes.Sum(l => l.Total);
}

/// <summary>M9 : courrier de mesures nouvelles adressé au Directeur Général de l'EPN.</summary>
public sealed record EtatCourrier(EnTete EnTete, IReadOnlyList<MesureCourrier> Mesures, string? Commentaire, string? PriseEnCompte, Identification Identification)
{
    public decimal Total => Mesures.Sum(m => m.Total);
}

/// <summary>Regroupe les entrées validées par nature et répartit leur coût entre les colonnes du courrier. Pur.</summary>
public static class ConstructeurCourrier
{
    /// <summary>Impôts et taxes à la charge de l'employeur, « y compris FDFP » : FDFP = TA (629132) + TFC (629133), sans ligne propre.</summary>
    public static readonly IReadOnlySet<string> ImpotPatronal = new HashSet<string> { "629131", "629132", "629133", "629139" };
    public static readonly IReadOnlySet<string> ImpotSalarial = new HashSet<string> { "629134" };
    public static readonly IReadOnlySet<string> RetraitePatronale = new HashSet<string> { "648120", "648210", "664200", "664300", "664320", "664900" };
    public static readonly IReadOnlySet<string> RetraiteSalariale = new HashSet<string> { "648110", "648220", "664310" };

    public static EtatCourrier Construire(EnTete entete, IReadOnlyList<MouvementCourrier> mouvements, string? commentaire, string? priseEnCompte, Identification identification)
    {
        var mesures = mouvements
            .Where(m => m.Resultat.Mouvement.Sens == Sens.Entree)
            .GroupBy(m => m.Resultat.Mouvement.Type)
            .OrderBy(g => g.Key)
            .Select(g => new MesureCourrier(LibellesMouvement.De(g.Key), g.Select(Ligne).ToList()))
            .ToList();
        return new EtatCourrier(entete, mesures, commentaire, priseEnCompte, identification);
    }

    private static LigneCourrier Ligne(MouvementCourrier m)
    {
        decimal Somme(Func<string, bool> filtre) => m.Resultat.Total.Lignes.Where(l => filtre(l.Key.Code)).Sum(l => l.Value);
        bool Autre(string c) => !ImpotPatronal.Contains(c) && !ImpotSalarial.Contains(c) && !RetraitePatronale.Contains(c) && !RetraiteSalariale.Contains(c);
        return new LigneCourrier(m.Nom ?? "(sans agent)", m.Matricule ?? "", Somme(Autre), Somme(RetraitePatronale.Contains),
            Somme(RetraiteSalariale.Contains), Somme(ImpotPatronal.Contains), Somme(ImpotSalarial.Contains));
    }
}
