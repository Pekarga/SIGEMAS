namespace Sigemas.Presentation;

/// <summary>Fenêtres de dialogue fournies par l'application WPF (remplacées par des réponses préparées dans les tests).</summary>
public interface IDialogues
{
    /// <summary>Chemin du fichier choisi, ou null si l'utilisateur annule.</summary>
    string? ChoisirFichier(string filtre);

    /// <summary>Fichiers choisis (choix multiple), liste vide si l'utilisateur annule.</summary>
    IReadOnlyList<string> ChoisirFichiers(string filtre);

    /// <summary>Chemin où enregistrer un fichier, ou null si l'utilisateur annule.</summary>
    string? ChoisirEmplacement(string filtre, string nomPropose);

    bool Confirmer(string question);

    /// <summary>Texte saisi, ou null si l'utilisateur annule.</summary>
    string? Demander(string question);

    /// <summary>Ouvre un fichier avec le programme habituel de Windows (un brouillon .eml s'ouvre dans la messagerie).</summary>
    void Ouvrir(string chemin);
}
