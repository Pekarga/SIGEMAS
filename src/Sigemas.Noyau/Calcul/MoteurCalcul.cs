namespace Sigemas.Noyau.Calcul;

/// <summary>M7 : calcule le coût d'un mouvement, ventilé par compte.</summary>
public static class MoteurCalcul
{
    public static ResultatMouvement Calculer(Mouvement m, ParametresExercice p)
    {
        Verifier(m, p);
        return CalculerSansVerifier(m, p);
    }

    /// <summary>Refuse les saisies incohérentes au lieu de produire un coût faux sans le dire.</summary>
    private static void Verifier(Mouvement m, ParametresExercice p)
    {
        if (m.DateEffet > p.ReferenceEncours)
            throw new ErreurMetier($"La date d'effet {m.DateEffet:dd/MM/yyyy} est postérieure au {p.ReferenceEncours:dd/MM/yyyy}, fin de l'exercice {p.ExerciceN1}.");
        switch (m)
        {
            case ChangementIndice c:
                if (c.AncienIndice <= 0) throw new ErreurMetier("L'ancien indice doit être positif.");
                VerifierBulletin(c.Bulletin);
                break;
            case SituationAgent s:
                VerifierBulletin(s.Bulletin);
                // Seuls les départs (retraite, décès) de l'année N sont comptés, sur 12 mois.
                if (s.Type is TypeMouvement.Retraite or TypeMouvement.Deces && s.DateEffet.Year != p.ExerciceN1 - 1)
                    throw new ErreurMetier($"Seuls les départs de l'année {p.ExerciceN1 - 1} sont comptés : date d'effet du {s.DateEffet:dd/MM/yyyy}.");
                if (s.Indemnites.Any(i => i.Montant < 0m)) throw new ErreurMetier("Une indemnité mensuelle ne peut pas être négative.");
                break;
            case VariationIndemnite v:
                if (v.AncienMontant < 0m || v.NouveauMontant < 0m) throw new ErreurMetier("Les montants de l'indemnité ne peuvent pas être négatifs.");
                if (v.Sens == Sens.Entree && v.NouveauMontant <= v.AncienMontant)
                    throw new ErreurMetier("Pour une entrée, le nouveau montant doit être supérieur à l'ancien.");
                if (v.Sens == Sens.Sortie && v.NouveauMontant >= v.AncienMontant)
                    throw new ErreurMetier("Pour une sortie, le nouveau montant doit être inférieur à l'ancien.");
                break;
            case RecrutementContractuel r:
                if (r.BrutImposable < 0m || r.ImpotSalarie < 0m) throw new ErreurMetier("Le salaire et l'impôt du contractuel ne peuvent pas être négatifs.");
                if (r.ImpotSalarie > r.BrutImposable) throw new ErreurMetier("L'impôt salarié ne peut pas dépasser le salaire brut imposable.");
                if (r.TauxAccidentTravail is < 0.02m or > 0.05m) throw new ErreurMetier("Le taux accident du travail doit être compris entre 2 % et 5 %.");
                break;
            case MontantForfaitaire f:
                if (f.Montant < 0m) throw new ErreurMetier("Le montant ne peut pas être négatif ; choisissez le sens Sortie pour une diminution.");
                break;
        }
    }

    private static void VerifierBulletin(Bulletin b)
    {
        if (b.SoldeBase < 0m || b.Its < 0m || b.BrutImposable < 0m)
            throw new ErreurMetier("Les montants du bulletin ne peuvent pas être négatifs.");
        if (b.BrutImposable > 0m && b.Its > b.BrutImposable)
            throw new ErreurMetier("L'ITS ne peut pas dépasser le brut imposable.");
    }

    private static ResultatMouvement CalculerSansVerifier(Mouvement m, ParametresExercice p) => m switch
    {
        ChangementIndice c => CalculerChangementIndice(c, p),
        SituationAgent s => CalculerSituationAgent(s, p),
        VariationIndemnite v => CalculerVariationIndemnite(v, p),
        MontantForfaitaire f => CalculerForfaitaire(f),
        RecrutementContractuel r => CalculerContractuel(r, p),
        _ => throw new ErreurMetier($"Mouvement non pris en charge : {m.GetType().Name}."),
    };

    private static ResultatMouvement CalculerChangementIndice(ChangementIndice c, ParametresExercice p)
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

    /// <summary>Guide DCB : rappel de la prise de service au 31/12/N, encours 12 mois ; un départ ne compte que l'encours.</summary>
    private static ResultatMouvement CalculerContractuel(RecrutementContractuel r, ParametresExercice p)
    {
        var (moisRappel, moisEncours) = r.Sens == Sens.Sortie ? (0m, 12m) : DecoupageRappelEncours.Calculer(r.DateEffet, p);
        var sbi = r.BrutImposable;
        var retraite = Math.Min(sbi, p.PlafondCnpsRetraite);
        var prestations = Math.Min(sbi, p.PlafondCnpsPrestations);
        var cnpsSalarie = retraite * p.TauxCnpsSalarie;
        var cnpsEmployeur = retraite * p.TauxCnpsRetraite
            + prestations * (p.TauxCnpsMaternite + p.TauxCnpsPrestationsFamiliales + r.TauxAccidentTravail);
        Ventilation Cout(decimal mois) => mois == 0m ? Ventilation.Vide : Ventilation.Vide
            .Avec(new CleCompte(ComptesReference.RemunerationContractuel, Population.Contractuel), Montants.Arrondir((sbi - cnpsSalarie - r.ImpotSalarie) * mois))
            .Avec(CleCompte.Permanent(ComptesReference.CnpsSalarie), Montants.Arrondir(cnpsSalarie * mois))
            .Avec(CleCompte.Permanent(ComptesReference.CnpsEmployeur), Montants.Arrondir(cnpsEmployeur * mois))
            .Avec(CleCompte.Permanent(ComptesReference.ImpotSalarie), Montants.Arrondir(r.ImpotSalarie * mois))
            .Avec(CleCompte.Permanent(ComptesReference.ImpotPatronal), Montants.Arrondir(sbi * p.TauxImpotPatronalContractuel * mois))
            .Avec(CleCompte.Permanent(ComptesReference.TaxeApprentissage), Montants.Arrondir(sbi * p.TauxTaxeApprentissage * mois))
            .Avec(CleCompte.Permanent(ComptesReference.Tfpc), Montants.Arrondir(sbi * p.TauxTfpc * mois));
        return new ResultatMouvement(r, Cout(moisRappel), Cout(moisEncours));
    }

    /// <summary>RG-05 : sortie = 12 mois d'encours ; entrée = mois de rappel et d'encours selon la date d'effet.</summary>
    private static ResultatMouvement CalculerSituationAgent(SituationAgent s, ParametresExercice p)
    {
        var (moisRappel, moisEncours) = s.Sens == Sens.Sortie
            ? (0m, 12m)
            : DecoupageRappelEncours.Calculer(s.DateEffet, p);
        return new ResultatMouvement(s, CoutAgent(s, moisRappel, p), CoutAgent(s, moisEncours, p));
    }

    private static Ventilation CoutAgent(SituationAgent s, decimal mois, ParametresExercice p)
    {
        if (mois == 0m) return Ventilation.Vide;
        var v = VentilerSiNonNul(s.Bulletin.SoldeBase * mois, s.Bulletin.Ratio, s.Categorie, p);
        foreach (var indemnite in s.Indemnites)
            v = v.Avec(CleCompte.Permanent(indemnite.CodeCompte), Montants.Arrondir(indemnite.Montant * mois));
        return v;
    }

    /// <summary>Écart de montant × durée ; RG-06 pour les primes trimestrielles.</summary>
    private static ResultatMouvement CalculerVariationIndemnite(VariationIndemnite v, ParametresExercice p)
    {
        var ecart = Math.Abs(v.NouveauMontant - v.AncienMontant); // le sens porte le signe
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

    private static Ventilation VentilerSiNonNul(decimal baseG, decimal ratio, Categorie categorie, ParametresExercice p)
        => baseG == 0m ? Ventilation.Vide : VentilationSalariale.Ventiler(baseG, ratio, categorie, p);
}
