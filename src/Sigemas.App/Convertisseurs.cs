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
