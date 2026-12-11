namespace Sigemas.Noyau.Calcul;

/// <summary>M7 : calcule le coût d'un mouvement, ventilé par compte.</summary>
public static class MoteurCalcul
{
    public static ResultatMouvement Calculer(Mouvement m, ParametresCampagne p) => m switch
    {
        ChangementIndice c => CalculerChangementIndice(c, p),
        SituationAgent s => CalculerSituationAgent(s, p),
        VariationIndemnite v => CalculerVariationIndemnite(v, p),
        MontantForfaitaire f => CalculerForfaitaire(f),
        _ => throw new ErreurMetier($"Mouvement non pris en charge : {m.GetType().Name}."),
    };

    private static ResultatMouvement CalculerChangementIndice(ChangementIndice c, ParametresCampagne p)
    {
        if (c.NouvelIndice <= c.AncienIndice)
            throw new ErreurMetier("Le nouvel indice doit être supérieur à l'ancien indice.");
        var ecartMensuel = (c.NouvelIndice - c.AncienIndice) * p.PointIndice;
        var (moisRappel, moisEncours) = DecoupageRappelEncours.Calculer(c.DateEffet, p);
        var ratio = c.Bulletin.Ratio;
        return new ResultatMouvement(c,
            VentilerSiNonNul(ecartMensuel * moisRappel, ratio, c.Categorie, p),
            VentilerSiNonNul(ecartMensuel * moisEncours, ratio, c.Categorie, p));
    }

    /// <summary>RG-05 : sortie = 12 mois d'encours ; entrée = mois de rappel et d'encours selon la date d'effet.</summary>
    private static ResultatMouvement CalculerSituationAgent(SituationAgent s, ParametresCampagne p)
    {
        var (moisRappel, moisEncours) = s.Sens == Sens.Sortie
            ? (0m, 12m)
            : DecoupageRappelEncours.Calculer(s.DateEffet, p);
        return new ResultatMouvement(s, CoutAgent(s, moisRappel, p), CoutAgent(s, moisEncours, p));
    }

    private static Ventilation CoutAgent(SituationAgent s, decimal mois, ParametresCampagne p)
    {
        if (mois == 0m) return Ventilation.Vide;
        var v = VentilerSiNonNul(s.Bulletin.SoldeBase * mois, s.Bulletin.Ratio, s.Categorie, p);
        foreach (var indemnite in s.Indemnites)
            v = v.Avec(CleCompte.Permanent(indemnite.CodeCompte), Montants.Arrondir(indemnite.Montant * mois));
        return v;
    }

    /// <summary>Écart de montant × durée ; RG-06 pour les primes trimestrielles.</summary>
    private static ResultatMouvement CalculerVariationIndemnite(VariationIndemnite v, ParametresCampagne p)
    {
        var ecart = v.NouveauMontant - v.AncienMontant;
        var (moisRappel, moisEncours) = DecoupageRappelEncours.Calculer(v.DateEffet, p);
        decimal rappel, encours;
        if (v.Periodicite == Periodicite.Trimestrielle)
        {
            rappel = ecart * (moisRappel / 3m);
            encours = v.DateEffet <= p.ReferenceRappel ? ecart * 4m : ecart * (moisEncours / 3m);
        }
        else
        {
            rappel = ecart * moisRappel;
            encours = ecart * moisEncours;
        }
        return new ResultatMouvement(v, SurCompte(v.Compte, rappel), SurCompte(v.Compte, encours));
    }

    private static ResultatMouvement CalculerForfaitaire(MontantForfaitaire f)
    {
        var montant = SurCompte(f.Compte, f.Montant);
        return f.Periode == Periode.Rappel
            ? new ResultatMouvement(f, montant, Ventilation.Vide)
            : new ResultatMouvement(f, Ventilation.Vide, montant);
    }

    private static Ventilation SurCompte(CleCompte compte, decimal montant)
    {
        var arrondi = Montants.Arrondir(montant);
        return arrondi == 0m ? Ventilation.Vide : Ventilation.Vide.Avec(compte, arrondi);
    }

    private static Ventilation VentilerSiNonNul(decimal baseG, decimal ratio, Categorie categorie, ParametresCampagne p)
        => baseG == 0m ? Ventilation.Vide : VentilationSalariale.Ventiler(baseG, ratio, categorie, p);
}
