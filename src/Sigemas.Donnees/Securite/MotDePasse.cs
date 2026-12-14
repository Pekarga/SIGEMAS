using System.Security.Cryptography;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Securite;

/// <summary>Hachage des mots de passe : PBKDF2-SHA256, 600 000 itérations, sel de 16 octets.</summary>
public static class MotDePasse
{
    private const int Iterations = 600_000;
    private const int TailleSel = 16;
    private const int TailleCle = 32;
    private const string Prefixe = "pbkdf2-sha256";

    public static string Hacher(string motDePasse)
    {
        if (motDePasse.Length < 8) throw new ErreurMetier("Le mot de passe doit contenir au moins 8 caractères.");
        var sel = RandomNumberGenerator.GetBytes(TailleSel);
        var cle = Rfc2898DeriveBytes.Pbkdf2(motDePasse, sel, Iterations, HashAlgorithmName.SHA256, TailleCle);
        return $"{Prefixe}${Iterations}${Convert.ToBase64String(sel)}${Convert.ToBase64String(cle)}";
    }

    public static bool Verifier(string motDePasse, string hache)
    {
        var parties = hache.Split('$');
        if (parties.Length != 4 || parties[0] != Prefixe || !int.TryParse(parties[1], out var iterations)) return false;
        try
        {
            var sel = Convert.FromBase64String(parties[2]);
            var attendue = Convert.FromBase64String(parties[3]);
            var cle = Rfc2898DeriveBytes.Pbkdf2(motDePasse, sel, iterations, HashAlgorithmName.SHA256, attendue.Length);
            return CryptographicOperations.FixedTimeEquals(cle, attendue);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
