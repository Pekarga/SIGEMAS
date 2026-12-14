using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Sigemas.App;

/// <summary>Visible quand la valeur liée n'est pas nulle.</summary>
public sealed class NonNulVersVisibilite : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is null ? Visibility.Collapsed : Visibility.Visible;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Inverse un booléen.</summary>
public sealed class Inverse : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => value is not true;
}

/// <summary>Libellé d'un profil : « Chargé d'étude » ou « Chef d'équipe ».</summary>
public sealed class LibelleProfil : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is Sigemas.Donnees.Entites.Profil.ChefEquipe ? "Chef d'équipe" : value is Sigemas.Donnees.Entites.Profil.ChargeEtude ? "Chargé d'étude" : value?.ToString() ?? "";
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Ton d'un cachet de statut : Succes (validée, ouvert), Attention (non validée, rouverte), Danger (à revoir), Neutre (clos, autre).</summary>
public sealed class TonStatut : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var t = value?.ToString() ?? "";
        if (t.StartsWith("Valid", StringComparison.Ordinal) || t == "Ouvert") return "Succes";
        if (t.StartsWith("À revoir", StringComparison.Ordinal) || t.StartsWith("Rejet", StringComparison.Ordinal)) return "Danger";
        if (t.StartsWith("Non validé", StringComparison.Ordinal) || t.StartsWith("Rouvert", StringComparison.Ordinal) || t.StartsWith("Brouillon", StringComparison.Ordinal)) return "Attention";
        return "Neutre";
    }
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Visible quand le nombre lié est supérieur à zéro.</summary>
public sealed class PositifVersVisibilite : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is int n && n > 0 ? Visibility.Visible : Visibility.Collapsed;
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Vrai quand la valeur liée est égale au paramètre (rubrique active de la navigation).</summary>
public sealed class EgalA : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => string.Equals(value?.ToString(), parameter?.ToString(), StringComparison.Ordinal);
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Initiales d'un identifiant ou d'un nom, pour la pastille de l'utilisateur.</summary>
public sealed class Initiales : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var mots = (value?.ToString() ?? "").Split([' ', '.', '-', '_'], StringSplitOptions.RemoveEmptyEntries);
        return mots.Length switch
        {
            0 => "",
            1 => mots[0][..Math.Min(2, mots[0].Length)].ToUpperInvariant(),
            _ => $"{char.ToUpperInvariant(mots[0][0])}{char.ToUpperInvariant(mots[1][0])}",
        };
    }
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
