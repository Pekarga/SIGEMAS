using System.Globalization;

namespace Sigemas.Donnees.Entites;

public enum ActionJournal { Connexion, EchecConnexion, Creation, Modification, Annulation, Validation, Reouverture, Import, Export, Cloture }

/// <summary>Ligne du journal des actions : jamais modifiée ni supprimée, chaînée à la précédente par empreinte.</summary>
public class EntreeJournal
{
    public long Id { get; set; }
    public DateTime HorodatageUtc { get; set; }
    public required string Utilisateur { get; set; }
    public required string Poste { get; set; }
    public ActionJournal Action { get; set; }
    public required string TypeObjet { get; set; }
    public required string IdObjet { get; set; }
    public string? CodeEpn { get; set; }
    public string? AncienneValeur { get; set; }
    public string? NouvelleValeur { get; set; }
    public required string EmpreintePrecedente { get; set; }
    public required string Empreinte { get; set; }

    /// <summary>Texte scellé par l'empreinte : les champs de l'horodatage à la nouvelle valeur.</summary>
    public string Contenu() => string.Join("|",
        HorodatageUtc.ToString("O", CultureInfo.InvariantCulture), Utilisateur, Poste, Action,
        TypeObjet, IdObjet, CodeEpn, AncienneValeur, NouvelleValeur);
}
