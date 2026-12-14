using System.Text;

namespace Sigemas.Donnees.Echanges;

/// <summary>
/// Brouillon de message au format .eml : la messagerie (Outlook, Courrier de Windows) l'ouvre en mode rédaction grâce à
/// l'en-tête X-Unsent. SIGEMAS n'envoie rien lui-même : l'utilisateur relit puis clique sur Envoyer.
/// </summary>
public static class BrouillonMail
{
    public static byte[] Creer(string? a, string objet, string corps, string nomPiece, byte[] piece)
    {
        var frontiere = "sigemas-" + Guid.NewGuid().ToString("N");
        var s = new StringBuilder();
        void Ligne(string texte = "") => s.Append(texte).Append("\r\n");
        static string Encode(string texte) => "=?utf-8?B?" + Convert.ToBase64String(Encoding.UTF8.GetBytes(texte)) + "?=";
        static string Base64(byte[] octets) => Convert.ToBase64String(octets, Base64FormattingOptions.InsertLineBreaks);

        Ligne("X-Unsent: 1");
        if (!string.IsNullOrWhiteSpace(a)) Ligne($"To: {a.Trim()}");
        Ligne($"Subject: {Encode(objet)}");
        Ligne("MIME-Version: 1.0");
        Ligne($"Content-Type: multipart/mixed; boundary=\"{frontiere}\"");
        Ligne();
        Ligne($"--{frontiere}");
        Ligne("Content-Type: text/plain; charset=utf-8");
        Ligne("Content-Transfer-Encoding: base64");
        Ligne();
        Ligne(Base64(Encoding.UTF8.GetBytes(corps.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal))));
        Ligne($"--{frontiere}");
        var nom = nomPiece.Replace("\"", "", StringComparison.Ordinal);
        Ligne($"Content-Type: application/octet-stream; name=\"{nom}\"");
        Ligne("Content-Transfer-Encoding: base64");
        Ligne($"Content-Disposition: attachment; filename=\"{nom}\"");
        Ligne();
        Ligne(Base64(piece));
        Ligne($"--{frontiere}--");
        return Encoding.UTF8.GetBytes(s.ToString());
    }
}
