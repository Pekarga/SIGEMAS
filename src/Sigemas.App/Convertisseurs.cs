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
