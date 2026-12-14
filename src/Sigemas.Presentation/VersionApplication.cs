namespace Sigemas.Presentation;

/// <summary>Numéro de version de SIGEMAS (fixé dans Directory.Build.props) et notes de l'historique des versions.</summary>
public static class VersionApplication
{
    /// <summary>Numéro à trois chiffres, par exemple « 1.1.0 ».</summary>
    public static string Numero { get; } = typeof(VersionApplication).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

    /// <summary>« Version 1.2.0 · chargé d'étude » : numéro et édition, affichés à la connexion et dans la barre latérale.</summary>
    public static string Texte => $"Version {Numero} · {EditionApplication.Libelle(EditionApplication.Courante)}";

    /// <summary>Lignes de la section « ## Version {numero} » de l'historique, sans le titre ; vide si la version n'y est pas.</summary>
    public static string Nouveautes(string historique, string numero)
    {
        var lignes = historique.Replace("\r\n", "\n").Split('\n');
        var debut = Array.FindIndex(lignes, l => l.StartsWith($"## Version {numero}", StringComparison.Ordinal)
            && (l.Length == $"## Version {numero}".Length || !char.IsDigit(l[$"## Version {numero}".Length]) && l[$"## Version {numero}".Length] != '.'));
        if (debut < 0) return "";
        var section = lignes.Skip(debut + 1).TakeWhile(l => !l.StartsWith("## ", StringComparison.Ordinal));
        return string.Join("\n", section).Trim();
    }
}
