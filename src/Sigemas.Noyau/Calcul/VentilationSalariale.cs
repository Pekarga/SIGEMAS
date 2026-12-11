namespace Sigemas.Noyau.Calcul;

/// <summary>RG-04 : ventilation d'un montant de solde de base G sur les comptes de personnel permanent.</summary>
public static class VentilationSalariale
{
    public static Ventilation Ventiler(decimal baseG, decimal ratio, Categorie categorie, ParametresCampagne p)
    {
        var i = baseG * p.TauxResidence;
        var k = baseG + i;
        return Ventilation.Vide
            .Avec(CleCompte.Permanent(ComptesReference.Traitement(categorie)), Montants.Arrondir(baseG * (1m - (p.TauxCgraeSalarie + ratio))))
            .Avec(CleCompte.Permanent(ComptesReference.IndemniteResidence), Montants.Arrondir(i * (1m - ratio)))
            .Avec(CleCompte.Permanent(ComptesReference.CgraePatronal), Montants.Arrondir(baseG * p.TauxCgraePatronal))
            .Avec(CleCompte.Permanent(ComptesReference.CgraeSalarie), Montants.Arrondir(baseG * p.TauxCgraeSalarie))
            .Avec(CleCompte.Permanent(ComptesReference.ImpotPatronal), Montants.Arrondir(k * p.TauxImpotPatronal))
            .Avec(CleCompte.Permanent(ComptesReference.TaxeApprentissage), Montants.Arrondir(k * p.TauxTaxeApprentissage))
            .Avec(CleCompte.Permanent(ComptesReference.Tfpc), Montants.Arrondir(k * p.TauxTfpc))
            .Avec(CleCompte.Permanent(ComptesReference.ImpotSalarie), Montants.Arrondir(k * ratio));
    }
}
