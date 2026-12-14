using System.Windows;

namespace Sigemas.App;

/// <summary>
/// Propriétés attachées du thème : icône d'un bouton, d'un onglet ou d'une entrée de navigation
/// (glyphe Segoe Fluent Icons / Segoe MDL2 Assets), et état actif d'une entrée de navigation.
/// </summary>
public static class Ui
{
    public static readonly DependencyProperty GlypheProperty = DependencyProperty.RegisterAttached(
        "Glyphe", typeof(string), typeof(Ui), new PropertyMetadata(null));
    public static string? GetGlyphe(DependencyObject o) => (string?)o.GetValue(GlypheProperty);
    public static void SetGlyphe(DependencyObject o, string? v) => o.SetValue(GlypheProperty, v);

    public static readonly DependencyProperty ActifProperty = DependencyProperty.RegisterAttached(
        "Actif", typeof(bool), typeof(Ui), new PropertyMetadata(false));
    public static bool GetActif(DependencyObject o) => (bool)o.GetValue(ActifProperty);
    public static void SetActif(DependencyObject o, bool v) => o.SetValue(ActifProperty, v);
}
