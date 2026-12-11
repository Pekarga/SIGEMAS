using System.Globalization;

namespace Sigemas.Donnees;

/// <summary>
/// Repère (Id et empreinte du dernier maillon) conservé hors de la table Journal : sans lui, effacer les dernières
/// lignes ou recalculer la fin de la chaîne passerait inaperçu. Il ne protège pas contre qui modifie aussi le repère.
/// </summary>
public interface IAncreJournal
{
    (long Id, string Empreinte)? Lire();
    void Ecrire(long id, string empreinte);
}

/// <summary>Repère dans un petit fichier à côté de la base locale.</summary>
public sealed class AncreFichier(string chemin) : IAncreJournal
{
    public (long Id, string Empreinte)? Lire()
    {
        if (!File.Exists(chemin)) return null;
        var parties = File.ReadAllText(chemin).Trim().Split(';');
        return parties.Length == 2 && long.TryParse(parties[0], CultureInfo.InvariantCulture, out var id) ? (id, parties[1]) : null;
    }

    public void Ecrire(long id, string empreinte)
    {
        var temporaire = chemin + ".tmp";
        File.WriteAllText(temporaire, string.Create(CultureInfo.InvariantCulture, $"{id};{empreinte}"));
        File.Move(temporaire, chemin, overwrite: true);
    }
}

/// <summary>Repère en mémoire (tests, bases temporaires).</summary>
public sealed class AncreMemoire : IAncreJournal
{
    private (long Id, string Empreinte)? _valeur;
    public (long Id, string Empreinte)? Lire() => _valeur;
    public void Ecrire(long id, string empreinte) => _valeur = (id, empreinte);
}
