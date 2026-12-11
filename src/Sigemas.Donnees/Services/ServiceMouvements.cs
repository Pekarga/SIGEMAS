using Sigemas.Donnees.Entites;
using Sigemas.Noyau;
using Sigemas.Noyau.Calcul;

namespace Sigemas.Donnees.Services;

/// <summary>M4/M5 : saisie des mouvements ; RG-09 : pièce obligatoire pour valider.</summary>
public class ServiceMouvements(SigemasContext db)
{
    public MouvementSaisi Ajouter(int campagneId, int epnId, int? agentId, Mouvement m)
    {
        var campagne = db.Campagnes.Single(c => c.Id == campagneId);
        MoteurCalcul.Calculer(m, campagne.Parametres); // rejette tout de suite une saisie invalide
        var saisi = new MouvementSaisi
        {
            CampagneId = campagneId, EpnId = epnId, AgentId = agentId, Type = m.Type, Sens = m.Sens,
            Statut = StatutMouvement.Brouillon, DonneesJson = MouvementSaisi.EnJson(m), CreeLe = DateTime.UtcNow,
        };
        db.Mouvements.Add(saisi);
        db.SaveChanges();
        return saisi;
    }

    public void JoindrePiece(int mouvementId, string nomFichier, byte[] contenu)
    {
        if (contenu.Length == 0) throw new ErreurMetier("La pièce justificative est vide.");
        var m = Charger(mouvementId);
        var piece = db.Pieces.SingleOrDefault(p => p.MouvementId == mouvementId);
        if (piece is null)
            db.Pieces.Add(new PieceJustificative { CampagneId = m.CampagneId, MouvementId = mouvementId, NomFichier = nomFichier, Contenu = contenu });
        else
            (piece.NomFichier, piece.Contenu) = (nomFichier, contenu);
        db.SaveChanges();
    }

    public void Valider(int mouvementId)
    {
        var m = Charger(mouvementId);
        if (!db.Pieces.Any(p => p.MouvementId == mouvementId))
            throw new ErreurMetier("Pièce justificative obligatoire pour valider le mouvement.");
        m.Statut = StatutMouvement.Valide;
        db.SaveChanges();
    }

    public void Supprimer(int mouvementId)
    {
        var m = Charger(mouvementId);
        db.Pieces.RemoveRange(db.Pieces.Where(p => p.MouvementId == mouvementId));
        db.Mouvements.Remove(m);
        db.SaveChanges();
    }

    private MouvementSaisi Charger(int mouvementId)
        => db.Mouvements.SingleOrDefault(x => x.Id == mouvementId)
           ?? throw new ErreurMetier($"Mouvement {mouvementId} introuvable.");
}
