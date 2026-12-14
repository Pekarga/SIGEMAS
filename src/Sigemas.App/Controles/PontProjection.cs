using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Sigemas.Noyau.Fiches;

namespace Sigemas.App.Controles;

/// <summary>
/// Pont de la projection d'une fiche (RG-01) : budget actuel N, moins les sorties, plus les entrées,
/// plus les ajustements, donne le projet N+1. Chaque barre flotte depuis le cumul précédent.
/// </summary>
public sealed class PontProjection : FrameworkElement
{
    public static readonly DependencyProperty TotalProperty = DependencyProperty.Register(
        nameof(Total), typeof(TotalFiche), typeof(PontProjection),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public TotalFiche? Total
    {
        get => (TotalFiche?)GetValue(TotalProperty);
        set => SetValue(TotalProperty, value);
    }

    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");
    private static readonly Typeface Police = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Typeface PoliceForte = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    /// <summary>Montant court : 2,35 Md, 845,2 M, 12 500.</summary>
    public static string Court(decimal v)
    {
        var a = Math.Abs(v);
        var signe = v < 0 ? "−" : "";
        if (a >= 1_000_000_000m) return signe + (a / 1_000_000_000m).ToString("0.00", Fr) + " Md";
        if (a >= 1_000_000m) return signe + (a / 1_000_000m).ToString("0.0", Fr) + " M";
        return signe + a.ToString("N0", Fr);
    }

    private Brush Pinceau(string cle, Color defaut) => TryFindResource(cle) as Brush ?? new SolidColorBrush(defaut);

    protected override void OnRender(DrawingContext dc)
    {
        var t = Total;
        var w = ActualWidth;
        var h = ActualHeight;
        if (t is null || w < 200 || h < 120) return;

        var neutre = Pinceau("BarreNeutre", Color.FromRgb(0x9A, 0xA3, 0xAF));
        var sortie = Pinceau("BarreSortie", Color.FromRgb(0xC2, 0x41, 0x0C));
        var entree = Pinceau("BarreEntree", Color.FromRgb(0x15, 0x80, 0x3D));
        var accent = Pinceau("Accent", Color.FromRgb(0x23, 0x51, 0x9C));
        var texte = Pinceau("Texte", Colors.Black);
        var secondaire = Pinceau("TexteSecondaire", Colors.Gray);
        var trait = new Pen(Pinceau("Separateur", Colors.LightGray), 1);
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        // (libellé, départ, arrivée, pinceau, valeur affichée)
        var apresSorties = t.Actuel - t.Sorties;
        var apresEntrees = apresSorties + t.Entrees;
        var barres = new (string Libelle, decimal De, decimal A, Brush Fond, string Valeur, bool Fort)[]
        {
            ("Actuel N", 0, t.Actuel, neutre, Court(t.Actuel), false),
            ("Sorties", t.Actuel, apresSorties, sortie, "−" + Court(t.Sorties), false),
            ("Entrées", apresSorties, apresEntrees, entree, "+" + Court(t.Entrees), false),
            ("Ajustements", apresEntrees, t.Projet, neutre, (t.Ajustement >= 0 ? "+" : "") + Court(t.Ajustement), false),
            ("Projet N+1", 0, t.Projet, accent, Court(t.Projet), true),
        };

        // Les totaux (milliards) écraseraient les mouvements (millions) : l'axe part sous le plus bas des cumuls,
        // les barres « Actuel N » et « Projet N+1 » partent de ce plancher. Les montants restent écrits en clair.
        var niveaux = new[] { t.Actuel, apresSorties, apresEntrees, t.Projet };
        var max = niveaux.Max();
        var bas0 = niveaux.Min();
        var ecart = max - bas0;
        var min = ecart == 0 ? Math.Min(0, bas0) : Math.Max(Math.Min(0, bas0), bas0 - ecart * 0.8m);
        if (max == min) max = min + 1;
        barres[0].De = min;
        barres[4].De = min;

        const double haut = 22, bas = 26;
        var zone = h - haut - bas;
        double Y(decimal v) => haut + zone * (double)((max - v) / (max - min));

        var pas = w / barres.Length;
        var largeur = Math.Min(56, pas * 0.5);
        dc.DrawLine(trait, new Point(0, Y(min) + 0.5), new Point(w, Y(min) + 0.5));

        for (var i = 0; i < barres.Length; i++)
        {
            var b = barres[i];
            var x = pas * i + (pas - largeur) / 2;
            var y1 = Y(Math.Max(b.De, b.A));
            var y2 = Y(Math.Min(b.De, b.A));
            dc.DrawRoundedRectangle(b.Fond, null, new Rect(x, y1, largeur, Math.Max(2, y2 - y1)), 3, 3);

            // Trait de liaison vers la barre suivante, au niveau du cumul.
            if (i < barres.Length - 1)
            {
                var yl = Y(b.A) + 0.5;
                dc.DrawLine(trait, new Point(x + largeur, yl), new Point(x + pas, yl));
            }

            var valeur = new FormattedText(b.Valeur, Fr, FlowDirection.LeftToRight, b.Fort ? PoliceForte : Police, 12, b.Fort ? accent : texte, dpi);
            dc.DrawText(valeur, new Point(x + largeur / 2 - valeur.Width / 2, y1 - valeur.Height - 3));
            var libelle = new FormattedText(b.Libelle, Fr, FlowDirection.LeftToRight, Police, 12, secondaire, dpi);
            dc.DrawText(libelle, new Point(pas * i + pas / 2 - libelle.Width / 2, h - bas + 6));
        }
    }
}
