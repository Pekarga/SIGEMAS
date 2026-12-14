using Sigemas.Donnees.Echanges;
using Sigemas.Noyau;

namespace Sigemas.Presentation;

/// <summary>Prépare un brouillon de mail avec sa pièce jointe et l'ouvre dans la messagerie : l'utilisateur relit puis envoie.</summary>
internal static class Messagerie
{
    public static void PreparerBrouillon(IDialogues dialogues, string a, string objet, string corps, string nomPiece, byte[] piece)
    {
        var dossier = Path.Combine(Path.GetTempPath(), "SIGEMAS", "Messages");
        var chemin = Path.Combine(dossier, Path.GetFileNameWithoutExtension(nomPiece) + ".eml");
        try
        {
            Directory.CreateDirectory(dossier);
            File.WriteAllBytes(chemin, BrouillonMail.Creer(a, objet, corps, nomPiece, piece));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ErreurMetier("Impossible de préparer le message : " + e.Message);
        }
        dialogues.Ouvrir(chemin);
    }

    public static string Prepare(string a) => $"Message préparé pour {a} : vérifiez-le dans votre messagerie puis cliquez sur Envoyer.";
}
