using System.Security.Cryptography;
using System.Text;

namespace Sigemas.Noyau.Audit;

/// <summary>Empreinte SHA-256 chaînée : chaque ligne du journal scelle la précédente (CI, piste d'audit).</summary>
public static class Empreinte
{
    /// <summary>Empreinte « précédente » de la toute première ligne.</summary>
    public const string Origine = "0000000000000000000000000000000000000000000000000000000000000000";

    public static string Calculer(string precedente, string contenu)
        => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(precedente + "\n" + contenu)));
}
