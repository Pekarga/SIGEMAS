using Sigemas.Donnees.Entites;

namespace Sigemas.Presentation;

/// <summary>Version livrée de SIGEMAS : celle du chef d'équipe (complète) ou celle du chargé d'étude.</summary>
public enum Edition { ChefEquipe, ChargeEtude }

/// <summary>
/// Édition choisie à la compilation (propriété MSBuild <c>Edition</c>, constante <c>EDITION_CHARGE_ETUDE</c>).
/// L'édition chargé d'étude n'accepte que les comptes chargé d'étude et ne contient pas les écrans du chef d'équipe.
/// </summary>
public static class EditionApplication
{
#if EDITION_CHARGE_ETUDE
    public static Edition Courante => Edition.ChargeEtude;
#else
    public static Edition Courante => Edition.ChefEquipe;
#endif

    public static string Libelle(Edition e) => e == Edition.ChargeEtude ? "chargé d'étude" : "chef d'équipe";

    /// <summary>Profils qui peuvent se connecter : l'édition chef d'équipe est complète, l'autre ne connaît que le chargé d'étude.</summary>
    public static IReadOnlyList<Profil> ProfilsAdmis(Edition e)
        => e == Edition.ChargeEtude ? [Profil.ChargeEtude] : [Profil.ChargeEtude, Profil.ChefEquipe];
}
