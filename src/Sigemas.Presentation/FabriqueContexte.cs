using Microsoft.EntityFrameworkCore;
using Sigemas.Donnees;
using Sigemas.Donnees.Securite;
using Sigemas.Donnees.Seed;

namespace Sigemas.Presentation;

/// <summary>
/// Donne un contexte neuf par opération, portant la session courante : après un refus le contexte est vidé (lot L0),
/// donc on ne le garde jamais d'une action à l'autre.
/// </summary>
public sealed class FabriqueContexte(Func<SigemasContext> creer)
{
    public Session? Session { get; set; }

    public SigemasContext Ouvrir()
    {
        var db = creer();
        db.Session = Session;
        return db;
    }

    /// <summary>Base locale du poste : créée ou mise à jour, nomenclature chargée si besoin.</summary>
    public static FabriqueContexte PourFichier(string chemin)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(chemin))!);
        using (var db = SigemasContext.Sqlite(chemin))
        {
            db.Database.Migrate();
            ChargeurNomenclature.Initialiser(db);
        }
        return new FabriqueContexte(() => SigemasContext.Sqlite(chemin));
    }
}
