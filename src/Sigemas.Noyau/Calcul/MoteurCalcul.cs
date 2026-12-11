namespace Sigemas.Noyau.Calcul;

/// <summary>M7 : calcule le coût d'un mouvement, ventilé par compte.</summary>
public static class MoteurCalcul
{
    public static ResultatMouvement Calculer(Mouvement m, ParametresCampagne p) => m switch
    {
        ChangementIndice c => CalculerChangementIndice(c, p),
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

    private static Ventilation VentilerSiNonNul(decimal baseG, decimal ratio, Categorie categorie, ParametresCampagne p)
        => baseG == 0m ? Ventilation.Vide : VentilationSalariale.Ventiler(baseG, ratio, categorie, p);
}
