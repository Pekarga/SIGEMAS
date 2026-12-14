using System.Reflection;
using PdfSharp.Fonts;

namespace Sigemas.Etats;

/// <summary>Polices Liberation Sans (SIL OFL 1.1) embarquées : le PDF est identique sous Windows et sous Linux.</summary>
public sealed class ResolveurPolices : IFontResolver
{
    public const string Famille = "Liberation Sans";
    private static readonly object Verrou = new();

    public static void Installer()
    {
        lock (Verrou)
            if (GlobalFontSettings.FontResolver is not ResolveurPolices) GlobalFontSettings.FontResolver = new ResolveurPolices();
    }

    public FontResolverInfo ResolveTypeface(string familyName, bool isBold, bool isItalic)
        => new(isBold ? "Bold" : "Regular", false, isItalic);

    public byte[] GetFont(string faceName)
    {
        using var flux = Assembly.GetExecutingAssembly().GetManifestResourceStream($"Sigemas.Etats.Polices.{faceName}.ttf")
            ?? throw new InvalidOperationException($"Police {faceName} absente.");
        using var copie = new MemoryStream();
        flux.CopyTo(copie);
        return copie.ToArray();
    }
}
