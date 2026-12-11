using Sigemas.Donnees.Entites;
using Sigemas.Noyau;

namespace Sigemas.Donnees.Seed;

/// <summary>Nomenclature des comptes de personnel (extraite du classeur « Entrées 2027 », 629134 ajouté).</summary>
public static class ChargeurNomenclature
{
    private const string Ressource = "Sigemas.Donnees.Seed.nomenclature.csv";

    public static IReadOnlyList<CompteBudgetaire> Lire()
    {
        using var flux = typeof(ChargeurNomenclature).Assembly.GetManifestResourceStream(Ressource)
            ?? throw new InvalidOperationException($"Ressource {Ressource} introuvable.");
        using var lecteur = new StreamReader(flux);
        var comptes = new List<CompteBudgetaire>();
        lecteur.ReadLine(); // en-tête : Ordre;Population;Rubrique;Code;Libelle
        while (lecteur.ReadLine() is { } ligne)
        {
            if (string.IsNullOrWhiteSpace(ligne)) continue;
            var c = ligne.Split(';');
            comptes.Add(new CompteBudgetaire(
                new CleCompte(c[3], Enum.Parse<Population>(c[1])), c[4], c[2], int.Parse(c[0])));
        }
        return comptes;
    }

    /// <summary>Insère la nomenclature si la table des comptes est vide.</summary>
    public static void Initialiser(SigemasContext db)
    {
        if (db.Comptes.Any()) return;
        db.Comptes.AddRange(Lire().Select(c => new Compte
        {
            Code = c.Cle.Code, Population = c.Cle.Population, Libelle = c.Libelle, Rubrique = c.Rubrique, Ordre = c.Ordre,
        }));
        db.ExecuterEnInstallation(() => db.SaveChanges());
    }
}
