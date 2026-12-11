using System.Globalization;
using Sigemas.Noyau.Fiches;

namespace Sigemas.Noyau.Controles;

/// <summary>Contrôles internes de la fiche (section 7) : CI-08 et CI-09 bloquants, CI-11 en alerte.</summary>
public static class ControlesFiche
{
    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

    public static IReadOnlyList<Anomalie> Evaluer(FicheBudgetaire fiche, IEnumerable<ResultatMouvement> resultats, ParametresCampagne p)
    {
        var anomalies = new List<Anomalie>();

        if (resultats.Any(r => r.Rappel.Total + r.Encours.Total != r.Total.Total))
            anomalies.Add(new("CI-08", NiveauControle.Bloquant, "Ventilation incohérente pour un mouvement.", "EPN"));

        foreach (var l in fiche.Lignes.Where(l => l.Projet != l.Actuel - l.Sorties + l.Entrees + l.Ajustement))
            anomalies.Add(new("CI-09", NiveauControle.Bloquant, $"Équation budgétaire fausse sur le compte {l.Compte.Cle.Code}.", Cle(l)));
        var t = fiche.TotalGeneral;
        if (t.Projet != fiche.Lignes.Sum(l => l.Projet) || t.Projet != t.Actuel - t.Sorties + t.Entrees + t.Ajustement)
            anomalies.Add(new("CI-09", NiveauControle.Bloquant, "Équation budgétaire fausse sur le total général.", "EPN"));

        foreach (var l in fiche.Lignes)
            if (Variation(l.Actuel, l.Projet, p) is string v)
                anomalies.Add(new("CI-11", NiveauControle.Alerte, $"Projet {l.Compte.Cle.Code} : {v}", Cle(l)));
        if (Variation(t.Actuel, t.Projet, p) is string vt)
            anomalies.Add(new("CI-11", NiveauControle.Alerte, $"Projet total de l'EPN : {vt}", "EPN"));

        return anomalies;
    }

    private static string Cle(LigneFiche l) => $"C:{l.Compte.Cle.Code}:{l.Compte.Cle.Population}";

    /// <summary>Fin du message CI-11, ou null si la variation reste dans le seuil (strict).</summary>
    private static string? Variation(decimal actuel, decimal projet, ParametresCampagne p)
    {
        if (actuel == 0m) return projet != 0m ? "nouveau compte, sans budget actuel." : null;
        var variation = (projet - actuel) / actuel;
        return Math.Abs(variation) > p.SeuilVariation
            ? string.Create(Fr, $"{variation * 100:+0.0;-0.0} % par rapport au budget actuel.")
            : null;
    }
}
